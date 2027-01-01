using System.Runtime.InteropServices;
using Microsoft.Extensions.Hosting.Systemd;
using Microsoft.Extensions.Hosting.WindowsServices;

namespace Tavrn.Hosting.Updates;

/// <summary>Runs something until the system or a person asks it to stop, as a service or in a console.</summary>
public static class ServiceRunner
{
    /// <param name="serviceName">The name of the Windows service.</param>
    /// <param name="run">
    /// Gets something to call when it is ready, and learns when it has to stop. Returns the exit code.
    /// </param>
    public static async Task<int> RunAsync(string serviceName, Func<Action, CancellationToken, Task<int>> run)
    {
        if (OperatingSystem.IsWindows() && WindowsServiceHelpers.IsWindowsService())
        {
            return WindowsService.Run(serviceName, run);
        }

        using var stopping = new CancellationTokenSource();
        var systemd = new SystemdNotifier();

        void Stop(PosixSignalContext signal)
        {
            // Otherwise the system would end this process at once.
            signal.Cancel = true;
            systemd.Notify(ServiceState.Stopping);
            stopping.Cancel();
        }

        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
        using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
        return await run(() => systemd.Notify(ServiceState.Ready), stopping.Token);
    }
}
