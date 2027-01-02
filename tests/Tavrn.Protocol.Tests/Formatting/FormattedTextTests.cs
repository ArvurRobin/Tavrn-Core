using System.Diagnostics;
using Tavrn.Protocol.Formatting;
using Xunit;

namespace Tavrn.Protocol.Tests.Formatting;

/// <summary>What docs/message-formatting.md promises.</summary>
public sealed class FormattedTextTests
{
    [Theory]
    [InlineData("a **b** c", "P(a Bold(b) c)")]
    [InlineData("*a* _b_", "P(Italic(a) Italic(b))")]
    [InlineData("__a__ ~~b~~ ||c||", "P(Underline(a) Strikethrough(b) Spoiler(c))")]
    [InlineData("***a***", "P(Bold(Italic(a)))")]
    [InlineData("**a *b* c**", "P(Bold(a Italic(b) c))")]
    [InlineData("***a* b**", "P(Bold(Italic(a) b))")]
    [InlineData("__*a*__", "P(Underline(Italic(a)))")]
    [InlineData("**a\nb**", "P(Bold(a\nb))")]
    [InlineData("||a||||b||", "P(Spoiler(a)Spoiler(b))")]
    [InlineData("|| a ||", "P(Spoiler( a ))")]
    public void Styles_AreRecognised(string text, string expected)
    {
        Assert.Equal(expected, TextPrinter.Print(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("2 * 3 * 4")]
    [InlineData("**a")]
    [InlineData("a**")]
    [InlineData("****")]
    [InlineData("||||")]
    [InlineData("~a~")]
    [InlineData("a || b")]
    [InlineData("snake_case_name")]
    [InlineData("*****a*****")]
    [InlineData("`a")]
    [InlineData("< a > b")]
    [InlineData("[a](b)")]
    [InlineData("#a")]
    [InlineData("#### a")]
    [InlineData("-")]
    [InlineData(">a")]
    [InlineData("```a")]
    [InlineData(@"C:\Users\anna")]
    public void WhatHasNoMeaning_StaysNormalText(string text)
    {
        Assert.Equal(text == "" ? "" : $"P({text})", TextPrinter.Print(text));
    }

    [Theory]
    [InlineData("5 *4 and *important*", "P(5 *4 and Italic(important))")]
    [InlineData("**a *b**", "P(Bold(a *b))")]
    [InlineData("*a **b*", "P(Italic(a **b))")]
    [InlineData("~~a **b", "P(~~a **b)")]
    public void MarksWithoutAPartner_StayInTheText(string text, string expected)
    {
        Assert.Equal(expected, TextPrinter.Print(text));
    }

    [Theory]
    [InlineData(@"\*a\*", "P(*a*)")]
    [InlineData(@"\<@5>", "P(<@5>)")]
    [InlineData(@"\# a", "P(# a)")]
    [InlineData(@"\\*a*", @"P(\Italic(a))")]
    [InlineData(@"\```a```", "P(```a```)")]
    public void Backslash_TakesTheMeaningAway(string text, string expected)
    {
        Assert.Equal(expected, TextPrinter.Print(text));
    }

    [Theory]
    [InlineData("`**a** <@5>`", "P(Code(**a** <@5>))")]
    [InlineData("``a`b``", "P(Code(a`b))")]
    [InlineData("`` ` ``", "P(Code(`))")]
    [InlineData("**`a**`**", "P(Bold(Code(a**)))")]
    [InlineData("```\na\n```", "Block[](a)")]
    [InlineData("```CSharp\nint a;\n\nint b;\n```", "Block[csharp](int a;\n\nint b;)")]
    [InlineData("```not a language\nb```", "Block[](not a language\nb)")]
    [InlineData("before ```a``` after", "P(before ) Block[](a) P( after)")]
    [InlineData("```\n# a\n> b\n```\n# c", "Block[](# a\n> b) H1(c)")]
    public void Code_HasNoFormattingInside(string text, string expected)
    {
        Assert.Equal(expected, TextPrinter.Print(text));
    }

    [Theory]
    [InlineData("# a\n## **b**\n### c\n-# d\ne", "H1(a) H2(Bold(b)) H3(c) Small(d) P(e)")]
    [InlineData("- a\n  - b\n* c", "Dot0(a) Dot1(b) Dot0(c)")]
    [InlineData("1. a\n2. b\n  10. c", "No1/0(a) No2/0(b) No10/1(c)")]
    [InlineData("> a\n> # b\nc", "Quote(P(a) H1(b)) P(c)")]
    [InlineData("a\n>>> b\n> c\n\nd", "P(a) Quote(P(b\n> c\n\nd))")]
    [InlineData("> ```\n> a\n> ```\nb", "Quote(Block[](a)) P(b)")]
    [InlineData("a\n\nb", "P(a\n\nb)")]
    [InlineData("a\r\n- b", "P(a) Dot0(b)")]
    public void Lines_BecomeBlocks(string text, string expected)
    {
        Assert.Equal(expected, TextPrinter.Print(text));
    }

    [Theory]
    [InlineData("see https://a.org/b_c_d.", "P(see Link[https://a.org/b_c_d](https://a.org/b_c_d).)")]
    [InlineData("(https://a.org/b_(c))", "P((Link[https://a.org/b_(c)](https://a.org/b_(c))))")]
    [InlineData("**https://a.org**", "P(Bold(Link[https://a.org](https://a.org)))")]
    [InlineData("||https://a.org||", "P(Spoiler(Link[https://a.org](https://a.org)))")]
    [InlineData("<https://a.org/.>", "P(Link[https://a.org/.](https://a.org/.))")]
    [InlineData("[*a*](https://a.org)", "P(Link[https://a.org](Italic(a)))")]
    [InlineData("[x] [a](https://a.org)", "P([x] Link[https://a.org](a))")]
    [InlineData("[a](javascript:alert)", "P([a](javascript:alert))")]
    [InlineData("https://", "P(https://)")]
    [InlineData("xhttps://a.org", "P(xhttps://a.org)")]
    public void Links_AreRecognised(string text, string expected)
    {
        Assert.Equal(expected, TextPrinter.Print(text));
    }

    [Fact]
    public void NameOfALink_CannotBeAnotherAddress()
    {
        string printed = TextPrinter.Print("[https://bank.org](https://evil.org)");

        Assert.DoesNotContain("Link[https://evil.org](https://bank.org", printed, StringComparison.Ordinal);
        Assert.Contains("Link[https://evil.org](https://evil.org)", printed, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("<@5> <@role:6> <@group:7> <@everyone>", "P(Person(5) Role(6) Group(7) Everyone(0))")]
    [InlineData("<:party:5>", "P(Emoji(party 5))")]
    [InlineData("<t:60> <t:-60:R> <t:0:T>", "P(DateAndTime(60) Relative(-60) LongTime(0))")]
    [InlineData("<@0> <@x> <@99999999999999999999> <t:60:x> <t:99999999999999>", null)]
    public void Specials_AreRecognised(string text, string? expected)
    {
        Assert.Equal(expected ?? $"P({text})", TextPrinter.Print(text));
    }

    [Theory]
    [InlineData("||a\n# b||", "P(Spoiler(a\n# b))")]
    [InlineData("||a\n> b||\n# c", "P(Spoiler(a\n> b)) H1(c)")]
    [InlineData("||```a```||", "P(Spoiler(Code(a)))")]
    [InlineData("*a ||b* c||", "P(*a Spoiler(b* c))")]
    [InlineData("||a\n# b", "P(||a) H1(b)")]
    public void Spoiler_IsNeverRevealedByWhatIsInside(string text, string expected)
    {
        Assert.Equal(expected, TextPrinter.Print(text));
    }

    [Fact]
    public void FindMentions_LooksEverywhereExceptInCode()
    {
        IEnumerable<TextPart.Mention> found = FormattedText.FindMentions(
            "> **<@1>** ||<@2>||\n- [<@3>](https://a.org)\n`<@4>` ```<@5>``` \\<@6> <@everyone>");

        Assert.Equal([1ul, 2, 3, 0], found.Select(mention => mention.Id));
        Assert.Empty(FormattedText.FindMentions("nobody"));
    }

    [Fact]
    public void ToPlainText_WritesOneLineAndHidesSpoilers()
    {
        string plain = FormattedText.ToPlainText(
            "# News\n- **one** <@5>\n1. ||secret|| `x`\n> [a](https://a.org) <:cat:7>\n```\ncode\nhere```<t:60>",
            mention => $"@{mention.Id}",
            moment => moment.Time.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal("News • one @5 1. ▮▮▮▮ x a :cat: code here 00:01", plain);
    }

    [Theory]
    [InlineData("*")]
    [InlineData("*a ")]
    [InlineData("**a *b ")]
    [InlineData("||")]
    [InlineData("||a ")]
    [InlineData("[")]
    [InlineData("[a](")]
    [InlineData("`")]
    [InlineData("`a``b")]
    [InlineData("```")]
    [InlineData("```a\n")]
    [InlineData("<")]
    [InlineData("<http://a")]
    [InlineData("http://(")]
    [InlineData("> ")]
    [InlineData("> a\n")]
    [InlineData("- ")]
    [InlineData("\\")]
    public void TextsMadeToSlowItDown_AreReadQuickly(string piece)
    {
        // Ten times the longest message. Even slow test machines need a few milliseconds if the time rises evenly, but
        // many seconds if it rises with the square.
        string text = string.Concat(Enumerable.Repeat(piece, 100_000 / piece.Length)) + "](https://a.org)";
        var watch = Stopwatch.StartNew();

        FormattedText.Parse(text);

        Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(3));
    }
}
