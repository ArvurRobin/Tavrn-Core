using Tavrn.Hosting.Security;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Security;

public sealed class LoginDelayTests
{
    private readonly TestClock _clock = new();
    private readonly LoginDelay _delay;

    public LoginDelayTests()
    {
        _delay = new LoginDelay(_clock);
    }

    [Fact]
    public void TryBegin_AfterFiveTries_WaitsLongerEachTime()
    {
        UseFreeTries("anna");

        foreach (int seconds in new[] { 30, 60, 120, 240, 480, 900, 900 })
        {
            Assert.False(_delay.TryBegin("anna", out TimeSpan wait));
            Assert.Equal(TimeSpan.FromSeconds(seconds), wait);

            _clock.Now += wait - TimeSpan.FromSeconds(1);
            Assert.False(_delay.TryBegin("anna", out _));

            _clock.Now += TimeSpan.FromSeconds(1);
            Assert.True(_delay.TryBegin("anna", out _));
        }
    }

    [Fact]
    public void TryBegin_CountsEachAccountAlone_IgnoringUpperAndLowerCase()
    {
        UseFreeTries("anna");

        Assert.False(_delay.TryBegin("ANNA", out _));
        Assert.True(_delay.TryBegin("bert", out _));
    }

    [Fact]
    public void Forget_GivesTheFreeTriesBack()
    {
        UseFreeTries("anna");

        _delay.Forget("Anna");

        UseFreeTries("anna");
        Assert.False(_delay.TryBegin("anna", out _));
    }

    [Fact]
    public void TryBegin_AfterAnHourWithoutATry_StartsAgain()
    {
        UseFreeTries("anna");

        _clock.Now += TimeSpan.FromHours(1);

        UseFreeTries("anna");
        Assert.False(_delay.TryBegin("anna", out _));
    }

    [Fact]
    public void TryBegin_WithVeryManyNames_StaysOpenAndKeepsTheKnown()
    {
        UseFreeTries("anna");
        for (int number = 0; number < 20_000; number++)
        {
            Assert.True(_delay.TryBegin($"invented{number}", out _));
        }

        Assert.True(_delay.TryBegin("bert", out _));
        Assert.False(_delay.TryBegin("anna", out _));
    }

    private void UseFreeTries(string name)
    {
        for (int count = 0; count < 5; count++)
        {
            Assert.True(_delay.TryBegin(name, out TimeSpan wait));
            Assert.Equal(TimeSpan.Zero, wait);
        }
    }
}
