using Xunit;

namespace Tavrn.LoadGenerator.Tests;

public sealed class DelayStatisticsTests
{
    private readonly DelayStatistics _delays = new();

    [Fact]
    public void Percentile_WithoutDelays_IsZero()
    {
        Assert.Equal(TimeSpan.Zero, _delays.Percentile(0.5));
    }

    [Theory]
    [InlineData(0.5, 50.1)]
    [InlineData(0.99, 99.1)]
    [InlineData(1.0, 100.1)]
    public void Percentile_OfOneToHundredMilliseconds_IsRoundedUp(double share, double expectedMilliseconds)
    {
        for (int milliseconds = 1; milliseconds <= 100; milliseconds++)
        {
            _delays.Record(TimeSpan.FromMilliseconds(milliseconds));
        }

        Assert.Equal(expectedMilliseconds, _delays.Percentile(share).TotalMilliseconds, precision: 3);
    }

    [Fact]
    public void Record_LongerThanTheLongestDelay_IsStillCounted()
    {
        _delays.Record(TimeSpan.FromMinutes(5));

        Assert.Equal(1, _delays.Count());
        Assert.True(_delays.Percentile(1) > TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void Record_FromManyThreads_LosesNothing()
    {
        Parallel.For(0, 100_000, number => _delays.Record(TimeSpan.FromMilliseconds(number % 50)));

        Assert.Equal(100_000, _delays.Count());
    }

    [Fact]
    public void Record_NeedsNoNewMemory()
    {
        _delays.Record(TimeSpan.FromMilliseconds(1));

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1_000; i++)
        {
            _delays.Record(TimeSpan.FromMilliseconds(i));
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
