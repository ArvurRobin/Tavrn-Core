using BenchmarkDotNet.Attributes;
using Tavrn.LoadGenerator;

namespace Tavrn.Core.Benchmarks;

/// <summary>Recording a delay must be cheap, or the load generator would measure itself.</summary>
[MemoryDiagnoser]
public class DelayStatisticsBenchmark
{
    private readonly DelayStatistics _delays = new();
    private readonly TimeSpan _delay = TimeSpan.FromMilliseconds(6);

    [Benchmark]
    public void Record()
    {
        _delays.Record(_delay);
    }
}
