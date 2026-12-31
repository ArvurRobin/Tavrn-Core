using Tavrn.Hosting.Security;
using Xunit;

namespace Tavrn.Hosting.Tests.Security;

public sealed class SessionKeyTests
{
    [Fact]
    public void TryRead_TheRevealedKey_FindsTheStoredHash()
    {
        var key = SessionKey.Create();

        Assert.Matches("^[A-Za-z0-9_-]{43}$", key.Reveal());
        Assert.True(SessionKey.TryRead(key.Reveal(), out SessionKey? read));
        Assert.Equal(key.Hash(), read.Hash());
        Assert.NotEqual(key.Hash(), SessionKey.Create().Hash());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA+A")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA A")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    public void TryRead_SomethingElseThanAKey_IsRefused(string? text)
    {
        Assert.False(SessionKey.TryRead(text, out _));
    }

    [Fact]
    public void ToString_HidesTheKey()
    {
        Assert.Equal("hidden", $"{SessionKey.Create()}");
    }
}
