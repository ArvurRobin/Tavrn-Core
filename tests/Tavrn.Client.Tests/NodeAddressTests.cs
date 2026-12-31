using Xunit;

namespace Tavrn.Client.Tests;

public sealed class NodeAddressTests
{
    [Theory]
    [InlineData("example.org", "example.org", 8080, "example.org:8080")]
    [InlineData(" example.org:9000 ", "example.org", 9000, "example.org:9000")]
    [InlineData("192.168.1.5:80", "192.168.1.5", 80, "192.168.1.5:80")]
    [InlineData("[::1]:9000", "::1", 9000, "[::1]:9000")]
    public void TryParse_ReadsWhatPeopleType(string text, string host, int port, string shown)
    {
        Assert.True(NodeAddress.TryParse(text, out NodeAddress? address));
        Assert.Equal(new NodeAddress(host, port), address);
        Assert.Equal(shown, address.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(":8080")]
    [InlineData("example.org:0")]
    [InlineData("example.org:99999")]
    [InlineData("https://example.org")]
    [InlineData("example.org/connect")]
    [InlineData("name@example.org")]
    [InlineData("two words")]
    public void TryParse_OfSomethingElse_IsRefused(string? text)
    {
        Assert.False(NodeAddress.TryParse(text, out _));
    }
}
