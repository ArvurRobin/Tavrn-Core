using Xunit;

namespace Tavrn.Protocol.Tests;

public sealed class KeyFingerprintTests
{
    // The official test value of SHA-256 for the text "abc".
    private const string Expected = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

    [Fact]
    public void From_IsTheHashOfTheKey()
    {
        Assert.Equal(Expected, KeyFingerprint.From("abc"u8).Text);
    }

    [Fact]
    public void TryParse_AcceptsWhatPeopleCopy()
    {
        Assert.True(KeyFingerprint.TryParse($" {Expected.ToUpperInvariant()}\n", out KeyFingerprint? fingerprint));
        Assert.Equal(KeyFingerprint.From("abc"u8), fingerprint);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ba7816bf")]
    [InlineData("xx7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
    public void TryParse_OfSomethingElse_IsRefused(string? text)
    {
        Assert.False(KeyFingerprint.TryParse(text, out _));
    }
}
