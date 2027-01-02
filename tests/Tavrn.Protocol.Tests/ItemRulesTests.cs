using Tavrn.Protocol.Messages;
using Xunit;

namespace Tavrn.Protocol.Tests;

/// <summary>Compares the limits with those of the concept.</summary>
public sealed class ItemRulesTests
{
    [Theory]
    [InlineData(ItemKind.Sticker, 128, 512, 512)]
    [InlineData(ItemKind.Emoji, 32, 128, 256)]
    [InlineData(ItemKind.Gif, 1, 640, 5 * 1024)]
    public void Rules_OfEachKind_FollowTheConcept(ItemKind kind, int smallest, int widest, int kilobytes)
    {
        ItemRules rules = ItemRules.Find(kind)!;

        Assert.Equal(kilobytes * 1024, rules.LargestBytes);
        Assert.True(rules.Fits(smallest, smallest));
        Assert.True(rules.Fits(widest, widest));
        Assert.False(rules.Fits(smallest - 1, smallest));
        Assert.False(rules.Fits(smallest, smallest - 1));
        Assert.False(rules.Fits(widest + 1, widest));
    }

    [Fact]
    public void Rules_OfAChannelThumbnail_KeepItSmall()
    {
        ItemRules rules = ItemRules.ChannelThumbnail;

        Assert.Equal(256 * 1024, rules.LargestBytes);
        Assert.True(rules.Fits(64, 64));
        Assert.True(rules.Fits(512, 512));
        Assert.False(rules.Fits(63, 64));
        Assert.False(rules.Fits(512, 513));
    }

    [Fact]
    public void Find_OfAnUnknownKind_ReturnsNothing()
    {
        Assert.Null(ItemRules.Find(ItemKind.Unspecified));
        Assert.Null(ItemRules.Find((ItemKind)99));
    }
}
