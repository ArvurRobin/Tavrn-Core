using BenchmarkDotNet.Running;

namespace Tavrn.Core.Benchmarks;

/// <summary>Measures the time and memory of single functions. Every benchmark class in this project is found.</summary>
internal static class Program
{
    private static void Main(string[] arguments)
    {
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(arguments);
    }
}
