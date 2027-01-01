using Xunit;

namespace Tavrn.Protocol.Tests;

public sealed class ServerIdTests
{
    [Fact]
    public void TryRead_OfAWrittenId_ReturnsTheSame()
    {
        var id = ServerId.Create();

        Assert.True(ServerId.TryRead(id.ToByteArray(), out ServerId read));
        Assert.True(ServerId.TryParse(id.ToString(), out ServerId parsed));
        Assert.Equal(id, read);
        Assert.Equal(id, parsed);
        Assert.NotEqual(id, ServerId.Create());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(17)]
    public void TryRead_OfAnotherLength_IsRefused(int length)
    {
        Assert.False(ServerId.TryRead(new byte[length], out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0011")]
    [InlineData("zz112233445566778899aabbccddeeff")]
    public void TryParse_OfSomethingElse_IsRefused(string? text)
    {
        Assert.False(ServerId.TryParse(text, out _));
    }
}
