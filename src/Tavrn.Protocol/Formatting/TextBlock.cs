namespace Tavrn.Protocol.Formatting;

/// <summary>A piece of a message that begins on a line of its own.</summary>
public abstract record TextBlock
{
    private TextBlock()
    {
    }

    /// <summary>Normal lines. The line breaks between them are part of the text.</summary>
    public sealed record Paragraph(IReadOnlyList<TextPart> Parts) : TextBlock;

    /// <summary>A heading, from 1 for the largest to 3.</summary>
    public sealed record Heading(int Level, IReadOnlyList<TextPart> Parts) : TextBlock;

    /// <summary>A line in small, pale letters.</summary>
    public sealed record SmallText(IReadOnlyList<TextPart> Parts) : TextBlock;

    /// <summary>One line of a list.</summary>
    /// <param name="Depth">How far it is moved to the right, from 0.</param>
    /// <param name="Number">Nothing if it begins with a dot instead.</param>
    /// <param name="Parts">What it says.</param>
    public sealed record ListLine(int Depth, int? Number, IReadOnlyList<TextPart> Parts) : TextBlock;

    /// <summary>Quoted lines. A quote never contains another one.</summary>
    public sealed record Quote(IReadOnlyList<TextBlock> Blocks) : TextBlock;

    /// <summary>Several lines of code.</summary>
    /// <param name="Language">In small letters, for the colours, or empty.</param>
    /// <param name="Text">The code. Nothing in it has a meaning.</param>
    public sealed record CodeBlock(string Language, string Text) : TextBlock;
}
