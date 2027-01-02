using System.Text;

namespace Tavrn.Protocol.Formatting;

/// <summary>Writes a message as one line without formatting.</summary>
internal sealed class PlainTextWriter
{
    // Always the same length, so that it does not say how long the hidden text is.
    private const string HiddenText = "▮▮▮▮";

    private readonly Func<TextPart.Mention, string> _nameMention;
    private readonly Func<TextPart.Moment, string> _writeMoment;
    private readonly StringBuilder _line = new();

    public PlainTextWriter(Func<TextPart.Mention, string> nameMention, Func<TextPart.Moment, string> writeMoment)
    {
        _nameMention = nameMention;
        _writeMoment = writeMoment;
    }

    public void Write(TextBlock block)
    {
        if (_line.Length > 0)
        {
            _line.Append(' ');
        }

        switch (block)
        {
            case TextBlock.Paragraph paragraph:
                Write(paragraph.Parts);
                break;

            case TextBlock.Heading heading:
                Write(heading.Parts);
                break;

            case TextBlock.SmallText small:
                Write(small.Parts);
                break;

            case TextBlock.ListLine line:
                _line.Append(line.Number is int number ? $"{number}. " : "• ");
                Write(line.Parts);
                break;

            case TextBlock.Quote quote:
                foreach (TextBlock inner in quote.Blocks)
                {
                    Write(inner);
                }

                break;

            case TextBlock.CodeBlock code:
                _line.Append(code.Text);
                break;
        }
    }

    public override string ToString()
    {
        return string.Join(' ', _line.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private void Write(IReadOnlyList<TextPart> parts)
    {
        foreach (TextPart part in parts)
        {
            Write(part);
        }
    }

    private void Write(TextPart part)
    {
        switch (part)
        {
            case TextPart.Plain plain:
                _line.Append(plain.Text);
                break;

            case TextPart.Styled { Style: TextStyle.Spoiler }:
                _line.Append(HiddenText);
                break;

            case TextPart.Styled styled:
                Write(styled.Parts);
                break;

            case TextPart.Code code:
                _line.Append(code.Text);
                break;

            case TextPart.Link link:
                Write(link.Parts);
                break;

            case TextPart.Mention mention:
                _line.Append(_nameMention(mention));
                break;

            case TextPart.Emoji emoji:
                _line.Append(':').Append(emoji.Reference.Name).Append(':');
                break;

            case TextPart.Moment moment:
                _line.Append(_writeMoment(moment));
                break;
        }
    }
}
