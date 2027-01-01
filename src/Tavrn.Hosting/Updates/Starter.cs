using System.ComponentModel;

namespace Tavrn.Hosting.Updates;

/// <summary>
/// Starts the right version of a program and watches it. If a new version does not work, it returns to the one before.
/// </summary>
/// <remarks>
/// It is a small process of its own, because a program cannot replace itself: somebody has to be left when the new
/// version fails.
/// </remarks>
public sealed class Starter
{
    private static readonly TimeSpan s_readyCheck = TimeSpan.FromMilliseconds(100);

    private readonly StarterOptions _options;
    private readonly Action _reportReady;
    private readonly Func<string, IReadOnlyList<string>, IRunningProgram> _start;
    private readonly UpdateFiles _files;
    private readonly InstalledPrograms _programs;

    /// <param name="options">What to start.</param>
    /// <param name="reportReady">Called whenever a version has started, to tell the system.</param>
    public Starter(StarterOptions options, Action reportReady)
        : this(options, reportReady, RunningProgram.Start)
    {
    }

    /// <summary>Lets tests replace the processes.</summary>
    internal Starter(
        StarterOptions options,
        Action reportReady,
        Func<string, IReadOnlyList<string>, IRunningProgram> start)
    {
        _options = options;
        _reportReady = reportReady;
        _start = start;
        _files = new UpdateFiles(options.DataFolder);
        _programs = new InstalledPrograms(_files.ProgramFolder, options.Trust);
    }

    /// <summary>Runs the program, through updates, until it ends or is asked to.</summary>
    /// <returns>The exit code of the program.</returns>
    public async Task<int> RunAsync(CancellationToken stopping)
    {
        // The machine went off while a new version was being tried. Nobody knows how far it got.
        if (_files.Load() is { IsTrying: true } interrupted)
        {
            _files.GoBack(interrupted);
        }

        while (true)
        {
            UpdateState state = _files.Load();
            int exitCode = state.Next is null
                ? await RunCurrentAsync(state, stopping)
                : await TryNextAsync(state, stopping);
            if (exitCode != StarterLink.UpdateExitCode)
            {
                return exitCode;
            }

            if (stopping.IsCancellationRequested)
            {
                return 0;
            }
        }
    }

    private async Task<int> RunCurrentAsync(UpdateState state, CancellationToken stopping)
    {
        CleanUp(state);
        using IRunningProgram program = Start(FindCurrent(state), [StarterLink.StartedArgument]);
        if (await IsReadyAsync(program, Timeout.InfiniteTimeSpan, stopping))
        {
            _reportReady();
        }

        return await WaitForEndAsync(program, stopping);
    }

    private async Task<int> TryNextAsync(UpdateState state, CancellationToken stopping)
    {
        _files.Save(state with { IsTrying = true });
        using IRunningProgram? program = TryStartNext(state);
        if (program is null || !await IsReadyAsync(program, _options.TrialLimit, stopping))
        {
            if (program is not null)
            {
                program.Kill();
                await program.Exit;
            }

            Console.Error.WriteLine($"Version {state.Next} does not work here. The version before it starts again.");
            _files.GoBack(state);
            return StarterLink.UpdateExitCode;
        }

        // First remembered and then opened. Otherwise, a power cut could undo what people have already written.
        _files.Keep(state);
        program.Open();
        _reportReady();
        return await WaitForEndAsync(program, stopping);
    }

    private IRunningProgram? TryStartNext(UpdateState state)
    {
        string? path = ReleaseVersion.TryParse(state.Next!, out Version? next) ? _programs.FindStart(next) : null;
        try
        {
            return path is null ? null : Start(path, [StarterLink.StartedArgument, StarterLink.ClosedArgument]);
        }
        catch (Win32Exception)
        {
            // The system cannot run the file at all.
            return null;
        }
    }

    private IRunningProgram Start(string path, string[] ownArguments)
    {
        File.Delete(_files.ReadyFile);
        return _start(path, [.. _options.Arguments, .. ownArguments]);
    }

    /// <summary>The newer of both: the one that was downloaded, or the one that was installed by hand.</summary>
    private string FindCurrent(UpdateState state)
    {
        return FindNewerDownload(state) is Version version && _programs.FindStart(version) is string path
            ? path
            : _options.OwnPath;
    }

    private Version? FindNewerDownload(UpdateState state)
    {
        return state.Current is string current
            && ReleaseVersion.TryParse(current, out Version? version)
            && version > _options.OwnVersion
                ? version
                : null;
    }

    private void CleanUp(UpdateState state)
    {
        try
        {
            _files.RemoveDatabaseCopy();
            _programs.RemoveOthers(FindNewerDownload(state));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Old files only need space. That must not keep the program from starting.
        }
    }

    /// <summary>Waits until the program works. Returns false if it ends, takes too long, or is stopped.</summary>
    private async Task<bool> IsReadyAsync(IRunningProgram program, TimeSpan limit, CancellationToken stopping)
    {
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        end.CancelAfter(limit);
        while (!program.Exit.IsCompleted && !end.IsCancellationRequested)
        {
            if (File.Exists(_files.ReadyFile))
            {
                return true;
            }

            await Task.WhenAny(program.Exit, Task.Delay(s_readyCheck, end.Token));
        }

        return false;
    }

    private async Task<int> WaitForEndAsync(IRunningProgram program, CancellationToken stopping)
    {
        await Task.WhenAny(program.Exit, Task.Delay(Timeout.InfiniteTimeSpan, stopping));
        if (!program.Exit.IsCompleted)
        {
            program.RequestStop();
            await Task.WhenAny(program.Exit, Task.Delay(_options.StopLimit, CancellationToken.None));
            if (!program.Exit.IsCompleted)
            {
                program.Kill();
            }
        }

        return await program.Exit;
    }
}
