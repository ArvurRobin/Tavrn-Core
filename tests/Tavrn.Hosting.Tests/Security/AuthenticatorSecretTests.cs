using Tavrn.Hosting.Security;
using Xunit;

namespace Tavrn.Hosting.Tests.Security;

public sealed class AuthenticatorSecretTests : IDisposable
{
    // The secret and the codes come from the official test values in RFC 6238, appendix B. Its codes have eight
    // digits, of which authenticator apps show the last six.
    private readonly AuthenticatorSecret _secret = new(new Secret("12345678901234567890"u8.ToArray()));

    public void Dispose()
    {
        _secret.Dispose();
    }

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1_111_111_109, "081804")]
    [InlineData(1_111_111_111, "050471")]
    [InlineData(1_234_567_890, "005924")]
    [InlineData(2_000_000_000, "279037")]
    [InlineData(20_000_000_000, "353130")]
    public void TryUse_WithTheOfficialTestValues_Accepts(long seconds, string code)
    {
        Assert.True(TryUse(code, seconds));
    }

    [Theory]
    [InlineData(-30, true)]
    [InlineData(30, true)]
    [InlineData(-60, false)]
    [InlineData(60, false)]
    public void TryUse_WithAClockThatIsOff_AcceptsOneStep(int secondsOff, bool isAccepted)
    {
        Assert.Equal(isAccepted, TryUse("050471", 1_111_111_111 + secondsOff));
    }

    [Theory]
    [InlineData("")]
    [InlineData("050472")]
    [InlineData("50471")]
    [InlineData("0504711")]
    [InlineData("abcdef")]
    public void TryUse_WithAWrongCode_IsRefused(string code)
    {
        Assert.False(TryUse(code, 1_111_111_111));
    }

    [Fact]
    public void TryUse_ASecondTime_IsRefused()
    {
        DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(1_111_111_111);

        Assert.True(_secret.TryUse("050 471", now, lastUsedStep: 0, out long usedStep));
        Assert.False(_secret.TryUse("050471", now, usedStep, out _));
    }

    [Fact]
    public void RevealAsAddress_EscapesNames()
    {
        string address = _secret.RevealAsAddress("Robin's Node & more", "Robin_1");

        Assert.Equal(
            "otpauth://totp/Robin%27s%20Node%20%26%20more:Robin_1?secret=GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ"
            + "&issuer=Robin%27s%20Node%20%26%20more",
            address);
    }

    [Fact]
    public void ToString_HidesTheSecret()
    {
        Assert.Equal("hidden", $"{_secret}");
    }

    private bool TryUse(string code, long seconds)
    {
        return _secret.TryUse(code, DateTimeOffset.FromUnixTimeSeconds(seconds), lastUsedStep: 0, out _);
    }
}
