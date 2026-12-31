using Google.Protobuf;
using Xunit;

namespace Tavrn.Protocol.Tests;

public sealed class ActionIdTests
{
    [Fact]
    public void TryRead_OfAWrittenId_ReturnsTheSame()
    {
        var id = ActionId.Create();

        Assert.True(ActionId.TryRead(ByteString.CopyFrom(id.ToByteArray()), out ActionId? read));
        Assert.Equal(id, read);
        Assert.NotEqual(id, ActionId.Create());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(17)]
    public void TryRead_OfAnotherLength_IsRefused(int length)
    {
        Assert.False(ActionId.TryRead(ByteString.CopyFrom(new byte[length]), out _));
    }
}
