using System.Globalization;
using Tavrn.Protocol.Formatting;

namespace Tavrn.Protocol.Tests.Formatting;

/// <summary>Writes what was read in a short form, such as "P(a Bold(b))", so that tests are easy to read.</summary>
internal static class TextPrinter
{
    public static string Print(string text)
    {
        return string.Join(' ', FormattedText.Parse(text).Select(Print));
    }

    private static string Print(TextBlock block)
    {
        return block switch
        {
            TextBlock.Paragraph paragraph => $"P({Print(paragraph.Parts)})",
            TextBlock.Heading heading => $"H{heading.Level}({Print(heading.Parts)})",
            TextBlock.SmallText small => $"Small({Print(small.Parts)})",
            TextBlock.ListLine { Number: null } line => $"Dot{line.Depth}({Print(line.Parts)})",
            TextBlock.ListLine line => $"No{line.Number}/{line.Depth}({Print(line.Parts)})",
            TextBlock.Quote quote => $"Quote({string.Join(' ', quote.Blocks.Select(Print))})",
            TextBlock.CodeBlock code => $"Block[{code.Language}]({code.Text})",
            _ => throw new ArgumentOutOfRangeException(nameof(block)),
        };
    }

    private static string Print(IReadOnlyList<TextPart> parts)
    {
        return string.Concat(parts.Select(Print));
    }

    private static string Print(TextPart part)
    {
        return part switch
        {
            TextPart.Plain plain => plain.Text,
            TextPart.Styled styled => $"{styled.Style}({Print(styled.Parts)})",
            TextPart.Code code => $"Code({code.Text})",
            TextPart.Link link => $"Link[{link.Address}]({Print(link.Parts)})",
            TextPart.Mention mention => $"{mention.Target}({mention.Id})",
            TextPart.Emoji emoji => $"Emoji({emoji.Reference.Name} {emoji.Reference.ItemId})",
            TextPart.Moment moment => string.Create(
                CultureInfo.InvariantCulture,
                $"{moment.Style}({moment.Time.ToUnixTimeSeconds()})"),
            _ => throw new ArgumentOutOfRangeException(nameof(part)),
        };
    }
}
