namespace Tavrn.Protocol.Formatting;

/// <summary>A piece of a line, from which apps build what they show.</summary>
public abstract record TextPart
{
    private TextPart()
    {
    }

    /// <summary>Text without anything special. It can contain line breaks.</summary>
    public sealed record Plain(string Text) : TextPart;

    /// <summary>Parts that share a look.</summary>
    public sealed record Styled(TextStyle Style, IReadOnlyList<TextPart> Parts) : TextPart;

    /// <summary>Code within a line. Nothing in it has a meaning.</summary>
    public sealed record Code(string Text) : TextPart;

    /// <summary>A link to a website.</summary>
    /// <param name="Address">Begins with "http://" or "https://". Apps show it before they open a named link.</param>
    /// <param name="Parts">What stands there, which is the address itself if the author has given no name.</param>
    public sealed record Link(string Address, IReadOnlyList<TextPart> Parts) : TextPart;

    /// <summary>Mentions someone.</summary>
    public sealed record Mention(MentionTarget Target, ulong Id) : TextPart;

    /// <summary>A custom emoji. Those of Unicode are normal text.</summary>
    public sealed record Emoji(EmojiReference Reference) : TextPart;

    /// <summary>A moment that every reader sees in the own time zone.</summary>
    public sealed record Moment(DateTimeOffset Time, MomentStyle Style) : TextPart;
}
