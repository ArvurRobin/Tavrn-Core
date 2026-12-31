using Tavrn.Hosting.Security;
using Xunit;

namespace Tavrn.Hosting.Tests.Security;

public sealed class OneTimeCodeTests
{
    [Fact]
    public void Reveal_ShowsFourGroupsOfFourWithoutLookAlikes()
    {
        string revealed = OneTimeCode.Create().Reveal();

        Assert.Matches("^([0-9A-HJKMNP-TV-Z]{4}-){3}[0-9A-HJKMNP-TV-Z]{4}$", revealed);
    }

    [Fact]
    public void Matches_TheRevealedCode_HoweverItIsTyped()
    {
        var code = OneTimeCode.Create();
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
        var code = OneTimeCode.Create();
        string revealed = code.Reveal();

        Assert.False(code.Matches(null));
        Assert.False(code.Matches(""));
        Assert.False(code.Matches(revealed[..^1]));
        Assert.False(code.Matches(revealed + "0"));
        Assert.False(code.Matches(OneTimeCode.Create().Reveal()));
        Assert.False(code.Matches(revealed + new string(' ', 1_000)));
    }

    [Fact]
    public void TryRead_TheRevealedCode_FindsTheStoredHash()
    {
        var code = OneTimeCode.Create();

        Assert.True(OneTimeCode.TryRead($" {code.Reveal().ToLowerInvariant()} ", out OneTimeCode? read));
        Assert.Equal(code.Hash(), read.Hash());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0000-0000-0000-000")]
    [InlineData("0000-0000-0000-00000")]
    [InlineData("0000-0000-0000-000U")]
    [InlineData("0000-0000-0000-000\u00e4")]
    public void TryRead_SomethingElseThanACode_IsRefused(string? entered)
    {
        Assert.False(OneTimeCode.TryRead(entered, out _));
    }

    [Fact]
    public void Hash_IsDifferentForEachCode()
    {
        var code = OneTimeCode.Create();

        Assert.Equal(code.Hash(), code.Hash());
        Assert.NotEqual(code.Hash(), OneTimeCode.Create().Hash());
        Assert.Equal(32, code.Hash().Length);
    }

    [Fact]
    public void ToString_HidesTheCode()
    {
        Assert.Equal("hidden", $"{OneTimeCode.Create()}");
    }
}
