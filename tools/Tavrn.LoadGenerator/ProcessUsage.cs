using System.Diagnostics;

namespace Tavrn.LoadGenerator;

/// <summary>Measures the memory and CPU that another program on this machine uses.</summary>
internal sealed class ProcessUsage : IDisposable
{
    private const double BytesPerMegabyte = 1024 * 1024;

    private readonly Process _process;
    private readonly long _startedAt;
    private readonly TimeSpan _cpuTimeAtStart;

    /// <summary>Starts measuring.</summary>
    /// <exception cref="ArgumentException">No program with this ID is running.</exception>
    public ProcessUsage(int processId)
    {
        _process = Process.GetProcessById(processId);
        _cpuTimeAtStart = _process.TotalProcessorTime;
        _startedAt = Stopwatch.GetTimestamp();
    }

    /// <summary>Returns the memory in use now and the average CPU use since the start.</summary>
    public UsageResult Read()
    {
        _process.Refresh();
        TimeSpan cpuTime = _process.TotalProcessorTime - _cpuTimeAtStart;

        return new UsageResult(
            MemoryMegabytes: _process.WorkingSet64 / BytesPerMegabyte,
            CpuPercentOfOneCore: cpuTime / Stopwatch.GetElapsedTime(_startedAt) * 100);
    }

    public void Dispose()
    {
        _process.Dispose();
    }
}
