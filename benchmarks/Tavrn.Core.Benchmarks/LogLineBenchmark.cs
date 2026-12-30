using BenchmarkDotNet.Attributes;
using Microsoft.Extensions.Logging;
using Tavrn.Hosting.Logging;

namespace Tavrn.Core.Benchmarks;

/// <summary>Building a log line happens on the thread that logs, so it must cost that thread little.</summary>
[MemoryDiagnoser]
public class LogLineBenchmark
{
    private readonly DateTimeOffset _time = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Benchmark]
    public string Format()
    {
        const string Text = "Started on port 8080 in 25 ms.";
        return LogLine.Format(_time, LogLevel.Information, "ServerStarted", Text, error: null);
    }
}
