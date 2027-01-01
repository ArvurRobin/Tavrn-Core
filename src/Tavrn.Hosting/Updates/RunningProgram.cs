using System.Diagnostics;

namespace Tavrn.Hosting.Updates;

/// <summary>A real program in its own process.</summary>
internal sealed class RunningProgram : IRunningProgram
{
    // Only the starter talks to systemd. The program must not do it as well.
    private const string SystemdVariable = "NOTIFY_SOCKET";

    private readonly Process _process;

    private RunningProgram(Process process)
    {
        _process = process;
        Exit = WaitAsync(process);
    }

    public Task<int> Exit { get; }

    public static IRunningProgram Start(string path, IReadOnlyList<string> arguments)
    {
        // The output goes where that of the starter goes.
        var start = new ProcessStartInfo(path, arguments) { RedirectStandardInput = true, UseShellExecute = false };
        start.Environment.Remove(SystemdVariable);
        Process process = Process.Start(start) ?? throw new InvalidOperationException("The program did not start.");
        return new RunningProgram(process);
    }

    public void Open()
    {
        try
        {
            _process.StandardInput.WriteLine(StarterLink.OpenMessage);
            _process.StandardInput.Flush();
        }
        catch (IOException)
        {
            // The program has just ended, which the starter notices by itself.
        }
    }

    public void RequestStop()
    {
        try
        {
            _process.StandardInput.Close();
        }
        catch (IOException)
        {
            // The same as above.
        }
    }

    public void Kill()
    {
        try
        {
            _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // It has just ended by itself.
        }
    }

    public void Dispose()
    {
        _process.Dispose();
    }

    private static async Task<int> WaitAsync(Process process)
    {
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
}
