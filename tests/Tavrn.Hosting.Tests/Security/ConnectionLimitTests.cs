using System.Net;
using Tavrn.Hosting.Security;
using Xunit;

namespace Tavrn.Hosting.Tests.Security;

public sealed class ConnectionLimitTests
{
    private static readonly IPAddress s_address = IPAddress.Parse("192.0.2.1");

    private readonly ConnectionLimit _limit = new(mostPerAddress: 2);

    [Fact]
    public void TryEnter_AboveTheLimit_IsRefusedUntilAConnectionEnds()
    {
        Assert.True(_limit.TryEnter(s_address));
        Assert.True(_limit.TryEnter(s_address));
        Assert.False(_limit.TryEnter(s_address));
        Assert.True(_limit.TryEnter(IPAddress.Parse("192.0.2.2")));

        _limit.Leave(s_address);

        Assert.True(_limit.TryEnter(s_address));
        Assert.False(_limit.TryEnter(s_address));
    }

    [Fact]
    public void TryEnter_CountsOneHomeNetworkAsOneAddress()
    {
        Assert.True(_limit.TryEnter(IPAddress.Parse("2001:db8:0:1::1")));
        Assert.True(_limit.TryEnter(IPAddress.Parse("2001:db8:0:1::2")));

        Assert.False(_limit.TryEnter(IPAddress.Parse("2001:db8:0:1::3")));
        Assert.True(_limit.TryEnter(IPAddress.Parse("2001:db8:0:2::1")));
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    public void TryEnter_FromTheSameMachine_IsNotLimited(string address)
    {
        for (int count = 0; count < 10; count++)
        {
            Assert.True(_limit.TryEnter(IPAddress.Parse(address)));
        }

        _limit.Leave(IPAddress.Parse(address));
    }

    [Fact]
    public void MostPerAddress_CanBeChangedWhileInUse()
    {
        _limit.TryEnter(s_address);
        _limit.TryEnter(s_address);

        _limit.MostPerAddress = 3;
        Assert.True(_limit.TryEnter(s_address));

        _limit.MostPerAddress = 1;
        _limit.Leave(s_address);
        Assert.False(_limit.TryEnter(s_address));
    }
}
