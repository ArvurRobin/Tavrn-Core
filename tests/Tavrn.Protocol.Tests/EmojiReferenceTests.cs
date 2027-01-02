using Xunit;

namespace Tavrn.Protocol.Tests;

public sealed class EmojiReferenceTests
{
    [Fact]
    public void TryParse_OfWhatToStringWrote_ReturnsTheSame()
    {
        var emoji = new EmojiReference("party_2", long.MaxValue);

        Assert.True(EmojiReference.TryParse(emoji.ToString(), out EmojiReference? read));
        Assert.Equal(emoji, read);
    }

    [Theory]
    [InlineData("")]
    [InlineData("👍")]
    [InlineData("<:party:0>")]
    [InlineData("<:party:-5>")]
    [InlineData("<:party:99999999999999999999>")]
    [InlineData("<:p:5>")]
    [InlineData("<:my party:5>")]
    [InlineData("<:party:5> ")]
    [InlineData("<:party:5><:party:5>")]
    public void TryParse_OfAnythingElse_Fails(string text)
    {
        Assert.False(EmojiReference.TryParse(text, out _));
    }

    [Fact]
    public void FindAll_ReturnsThemInTheirOrder()
    {
        IEnumerable<EmojiReference> found = EmojiReference.FindAll("Yes <:party:5>, <: no :6> <:cat:7><:party:5>");

        Assert.Equal([new("party", 5), new("cat", 7), new("party", 5)], found);
    }

    [Theory]
    [InlineData("party", true)]
    [InlineData("p", false)]
    [InlineData("party time", false)]
    [InlineData("pärty", false)]
    [InlineData("a23456789012345678901234567890123", false)]
    public void IsNameAllowed_OnlyAcceptsWhatFitsIntoAReference(string name, bool isAllowed)
    {
        Assert.Equal(isAllowed, EmojiReference.IsNameAllowed(name));
    }
}
