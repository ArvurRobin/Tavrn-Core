using System.Net;
using Tavrn.Hosting.Security;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Security;

public sealed class AddressLimitTests
{
    private readonly TestClock _clock = new();
    private readonly AddressLimit _limit;

    public AddressLimitTests()
    {
        _limit = new AddressLimit(mostPerAddress: 2, TimeSpan.FromHours(1), _clock);
    }

    [Fact]
    public void TryCount_AboveTheLimit_IsRefusedUntilThePeriodEnds()
    {
        Assert.True(TryCount("192.0.2.1"));
        Assert.True(TryCount("192.0.2.1"));
        Assert.False(TryCount("192.0.2.1"));
        Assert.True(TryCount("192.0.2.2"));

        _clock.Now += TimeSpan.FromMinutes(59);
        Assert.False(TryCount("192.0.2.1"));

        _clock.Now += TimeSpan.FromMinutes(1);
        Assert.True(TryCount("192.0.2.1"));
    }

    [Theory]
    [InlineData("2001:db8:0:1::1", "2001:db8:0:1:ffff::2", true)]
    [InlineData("2001:db8:0:1::1", "2001:db8:0:2::1", false)]
    [InlineData("192.0.2.1", "::ffff:192.0.2.1", true)]
    public void TryCount_CountsOneHomeNetworkAsOneAddress(string first, string second, bool isSame)
    {
        TryCount(first);
        TryCount(first);

        Assert.Equal(!isSame, TryCount(second));
    }

    [Fact]
    public void TryCount_WithVeryManyAddresses_RefusesNewOnesAndKeepsTheKnown()
    {
        for (int number = 0; number < 20_000; number++)
        {
            Assert.True(_limit.TryCount(new IPAddress(number)));
        }

        Assert.False(TryCount("192.0.2.1"));
        Assert.True(_limit.TryCount(new IPAddress(0)));
    }

    private bool TryCount(string address)
    {
        return _limit.TryCount(IPAddress.Parse(address));
    }
}
