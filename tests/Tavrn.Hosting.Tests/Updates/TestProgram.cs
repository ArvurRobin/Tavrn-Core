using Tavrn.Hosting.Updates;

namespace Tavrn.Hosting.Tests.Updates;

/// <summary>Stands in for a started program.</summary>
internal sealed class TestProgram(string path, IReadOnlyList<string> arguments) : IRunningProgram
{
    private readonly TaskCompletionSource<int> _exit = new();

    public string Path { get; } = path;

    public IReadOnlyList<string> Arguments { get; } = arguments;

    public bool IsOpen { get; private set; }

    public bool WasKilled { get; private set; }

    public bool IgnoresStop { get; init; }

    public Task<int> Exit => _exit.Task;

    public void End(int exitCode)
    {
        _exit.TrySetResult(exitCode);
    }

    public void Open()
    {
        IsOpen = true;
    }

    public void RequestStop()
    {
        if (!IgnoresStop)
        {
            End(0);
        }
    }

    public void Kill()
    {
        WasKilled = true;
        End(137);
    }

    public void Dispose()
    {
        // Nothing to free.
    }
}
