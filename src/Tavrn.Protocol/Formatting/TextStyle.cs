namespace Tavrn.Protocol.Formatting;

/// <summary>How a part of a text looks. Several apply at once when one part lies in another.</summary>
public enum TextStyle
{
    /// <summary>Written as "**text**".</summary>
    Bold,

    /// <summary>Written as "*text*" or "_text_".</summary>
    Italic,

    /// <summary>Written as "__text__".</summary>
    Underline,

    /// <summary>Written as "~~text~~".</summary>
    Strikethrough,

    /// <summary>Written as "||text||", and hidden until the reader clicks on it.</summary>
    Spoiler,
}
