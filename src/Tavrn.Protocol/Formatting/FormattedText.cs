namespace Tavrn.Protocol.Formatting;

/// <summary>
/// Reads the formatting in messages, which is described in docs/message-formatting.md. The Node stores and sends texts
/// the way people wrote them, and every app uses this class to show them. So they look the same everywhere.
///
/// Every text is valid. Marks without a partner are normal text. Reading takes time in proportion to the length, also
/// for texts that were made to slow it down.
/// </summary>
public static class FormattedText
{
    /// <summary>Reads the text of a message.</summary>
    public static IReadOnlyList<TextBlock> Parse(string text)
    {
        // Apps on Windows may send both characters of a line break.
        return new BlockReader(text.ReplaceLineEndings("\n"), isInQuote: false).ReadAll();
    }

    /// <summary>
    /// Returns everyone who is mentioned, in the order of the text. The same mention can come several times. What
    /// stands in code is none.
    /// </summary>
    public static IEnumerable<TextPart.Mention> FindMentions(string text)
    {
        // Nearly no message has one, and this check is much faster than reading the formatting.
        return text.Contains(SpecialReader.MentionStart, StringComparison.Ordinal)
            ? Parse(text).SelectMany(ListParts).SelectMany(ListAll).OfType<TextPart.Mention>()
            : [];
    }

    /// <summary>Turns a text into one line for notifications. Spoilers stay hidden.</summary>
    /// <param name="text">The text of a message.</param>
    /// <param name="nameMention">Returns what stands for a mention, for example "@Anna".</param>
    /// <param name="writeMoment">Writes a moment in the language and time zone of the user.</param>
    public static string ToPlainText(
        string text,
        Func<TextPart.Mention, string> nameMention,
        Func<TextPart.Moment, string> writeMoment)
    {
        var writer = new PlainTextWriter(nameMention, writeMoment);
        foreach (TextBlock block in Parse(text))
        {
            writer.Write(block);
        }

        return writer.ToString();
    }

    private static IEnumerable<TextPart> ListParts(TextBlock block)
    {
        return block switch
        {
            TextBlock.Paragraph paragraph => paragraph.Parts,
            TextBlock.Heading heading => heading.Parts,
            TextBlock.SmallText small => small.Parts,
            TextBlock.ListLine line => line.Parts,
            TextBlock.Quote quote => quote.Blocks.SelectMany(ListParts),
            _ => [],
        };
    }

    /// <summary>Returns a part together with everything in it.</summary>
    private static IEnumerable<TextPart> ListAll(TextPart part)
    {
        IEnumerable<TextPart> inner = part switch
        {
            TextPart.Styled styled => styled.Parts.SelectMany(ListAll),
            TextPart.Link link => link.Parts.SelectMany(ListAll),
            _ => [],
        };
        return inner.Prepend(part);
    }
}
