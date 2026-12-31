using Xunit;

namespace Tavrn.Client.Tests;

public sealed class ReconnectWaitTests
{
    [Theory]
    [InlineData(0, 0.5, 1)]
    [InlineData(1, 1, 2)]
    [InlineData(5, 16, 32)]
    [InlineData(6, 30, 60)]
    [InlineData(1_000_000, 30, 60)]
    public void Choose_GrowsWithEachFailureUpToAMinute(int failedTries, double fewestSeconds, double mostSeconds)
    {
        for (int i = 0; i < 100; i++)
        {
            Assert.InRange(ReconnectWait.Choose(failedTries).TotalSeconds, fewestSeconds, mostSeconds);
        }
    }

    [Fact]
    public void Choose_DiffersFromAppToApp()
    {
        IEnumerable<TimeSpan> waits = Enumerable.Range(0, 50).Select(_ => ReconnectWait.Choose(6));

        Assert.True(waits.Distinct().Count() > 1);
    }
}
