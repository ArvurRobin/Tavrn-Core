using Xunit;

namespace Tavrn.Protocol.Tests;

public sealed class ProtocolVersionTests
{
    [Theory]
    [InlineData(ProtocolVersion.Current, ProtocolVersion.OldestSupported, VersionMatch.Fits)]
    [InlineData(ProtocolVersion.Current + 5, ProtocolVersion.Current, VersionMatch.Fits)]
    [InlineData(ProtocolVersion.Current + 5, ProtocolVersion.Current + 1, VersionMatch.ThisSideOutdated)]
    [InlineData(ProtocolVersion.OldestSupported - 1, 0, VersionMatch.OtherSideOutdated)]
    public void Compare_NamesTheSideThatIsTooOld(uint version, uint oldestSupported, VersionMatch expected)
    {
        Assert.Equal(expected, ProtocolVersion.Compare(version, oldestSupported));
    }
}
