using Tavrn.Hosting.Security;
using Xunit;

namespace Tavrn.Hosting.Tests.Security;

public sealed class SetupCodeTests
{
    [Fact]
    public void Reveal_ShowsFourGroupsOfFourWithoutLookAlikes()
    {
        string revealed = SetupCode.Create().Reveal();

        Assert.Matches("^([0-9A-HJKMNP-TV-Z]{4}-){3}[0-9A-HJKMNP-TV-Z]{4}$", revealed);
    }

    [Fact]
    public void Matches_TheRevealedCode_HoweverItIsTyped()
    {
        var code = SetupCode.Create();
        string revealed = code.Reveal();
        string withLookAlikes = revealed.Replace('0', 'o').Replace('1', 'l');

        Assert.True(code.Matches(revealed));
        Assert.True(code.Matches(revealed.ToLowerInvariant()));
        Assert.True(code.Matches($"  {revealed.Replace('-', ' ')}\n"));
        Assert.True(code.Matches(revealed.Replace("-", "", StringComparison.Ordinal)));
        Assert.True(code.Matches(withLookAlikes));
    }

    [Fact]
    public void Matches_AnythingElse_IsRefused()
    {
        var code = SetupCode.Create();
        string revealed = code.Reveal();

        Assert.False(code.Matches(null));
        Assert.False(code.Matches(""));
        Assert.False(code.Matches(revealed[..^1]));
        Assert.False(code.Matches(revealed + "0"));
        Assert.False(code.Matches(SetupCode.Create().Reveal()));
        Assert.False(code.Matches(revealed + new string(' ', 1_000)));
    }

    [Fact]
    public void ToString_HidesTheCode()
    {
        Assert.Equal("hidden", $"{SetupCode.Create()}");
    }
}
