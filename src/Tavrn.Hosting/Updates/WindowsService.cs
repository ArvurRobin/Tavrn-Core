using System.Runtime.Versioning;
using System.ServiceProcess;

namespace Tavrn.Hosting.Updates;

/// <summary>Speaks with the service manager of Windows.</summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsService : ServiceBase
{
    private const int UnexpectedEnd = 1;

    // How long Windows waits for the end. Slightly more than the starter gives the program.
    private static readonly TimeSpan s_stopLimit = TimeSpan.FromSeconds(45);

    private readonly Func<Action, CancellationToken, Task<int>> _run;
    private readonly CancellationTokenSource _stopping = new();
    private Task _running = Task.CompletedTask;

    private WindowsService(string name, Func<Action, CancellationToken, Task<int>> run)
    {
        ServiceName = name;
        CanShutdown = true;
        _run = run;
    }

    /// <summary>Blocks until the service has ended.</summary>
    public static int Run(string name, Func<Action, CancellationToken, Task<int>> run)
    {
        using var service = new WindowsService(name, run);
        Run(service);
        return service.ExitCode;
    }

    /// <summary>Returns at once, because Windows gives up on services that start slowly.</summary>
    protected override void OnStart(string[] args)
    {
        _running = Task.Run(WatchAsync);
    }

    protected override void OnStop()
    {
        RequestAdditionalTime(s_stopLimit);
        _stopping.Cancel();

        // Windows takes the return of this method as the end of the service.
        ((IAsyncResult)_running).AsyncWaitHandle.WaitOne(s_stopLimit);
    }

    protected override void OnShutdown()
    {
        OnStop();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _stopping.Dispose();
        }

        base.Dispose(disposing);
    }

    private async Task WatchAsync()
    {
        try
        {
            ExitCode = await _run(static () => { }, _stopping.Token);
        }
        catch (Exception)
        {
            // Without this, Windows would show a service that runs, although nothing does.
            ExitCode = UnexpectedEnd;
        }

        if (!_stopping.IsCancellationRequested)
        {
            // The program has ended by itself. With an exit code, Windows starts the service again.
            _running = Task.CompletedTask;
            Stop();
        }
    }
}
