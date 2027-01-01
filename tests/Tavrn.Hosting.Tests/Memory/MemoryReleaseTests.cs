using Tavrn.Hosting.Memory;
using Xunit;

namespace Tavrn.Hosting.Tests.Memory;

public sealed class MemoryReleaseTests
{
    [Theory]
    [InlineData(5, 100, true)]
    [InlineData(5, 3, false)]
    [InlineData(2000, 100, false)]
    public void IsDue_OnlyWhenARushHasEnded(int processorTimeMs, int collections, bool isDue)
    {
        Assert.Equal(isDue, MemoryRelease.IsDue(TimeSpan.FromMilliseconds(processorTimeMs), collections));
    }

    [Fact]
    public void Release_KeepsWhatIsInUse()
    {
        byte[] used = [1, 2, 3];

        MemoryRelease.Release();

        Assert.Equal([1, 2, 3], used);
    }
}
