using System.Globalization;

namespace Tavrn.Protocol.Formatting;

/// <summary>Reads what stands between "&lt;" and "&gt;": mentions, custom emojis, moments and links.</summary>
internal static class SpecialReader
{
    public const string MentionStart = "<@";

    private const string RoleStart = "<@role:";
    private const string GroupStart = "<@group:";
    private const string Everyone = "<@everyone>";
    private const string EmojiStart = "<:";
    private const string MomentStart = "<t:";

    // The longest is a custom emoji, with 32 letters for the name and 19 digits.
    private const int LongestMark = 60;

    /// <summary>Reads a mark at the beginning of the text.</summary>
    /// <param name="text">Begins with "&lt;".</param>
    /// <param name="length">How long the mark is.</param>
    /// <returns>Nothing if it is normal text.</returns>
    public static TextPart? Read(ReadOnlySpan<char> text, out int length)
    {
        length = 0;
        if (text.StartsWith("<http", StringComparison.Ordinal))
        {
            return ReadLink(text, out length);
        }

        int end = text[..Math.Min(text.Length, LongestMark)].IndexOf('>');
        if (end < 0)
        {
            return null;
        }

        length = end + 1;
        ReadOnlySpan<char> mark = text[..length];
        if (mark.StartsWith(MentionStart, StringComparison.Ordinal))
        {
            return ReadMention(mark);
        }

        if (mark.StartsWith(EmojiStart, StringComparison.Ordinal))
        {
            return EmojiReference.TryParse(mark.ToString(), out EmojiReference? emoji)
                ? new TextPart.Emoji(emoji)
                : null;
        }

        return mark.StartsWith(MomentStart, StringComparison.Ordinal) ? ReadMoment(mark[MomentStart.Length..^1]) : null;
    }

    private static TextPart.Mention? ReadMention(ReadOnlySpan<char> mark)
    {
        if (mark.SequenceEqual(Everyone))
        {
            return new TextPart.Mention(MentionTarget.Everyone, Id: 0);
        }

        (MentionTarget target, int start) = mark.StartsWith(RoleStart, StringComparison.Ordinal)
            ? (MentionTarget.Role, RoleStart.Length)
            : mark.StartsWith(GroupStart, StringComparison.Ordinal)
                ? (MentionTarget.Group, GroupStart.Length)
                : (MentionTarget.Person, MentionStart.Length);

        // Nodes store IDs as numbers with a sign.
        return long.TryParse(mark[start..^1], NumberStyles.None, CultureInfo.InvariantCulture, out long id) && id > 0
            ? new TextPart.Mention(target, (ulong)id)
            : null;
    }

    private static TextPart.Moment? ReadMoment(ReadOnlySpan<char> content)
    {
        MomentStyle? style = MomentStyle.DateAndTime;
        int colon = content.IndexOf(':');
        if (colon >= 0)
        {
            style = content[(colon + 1)..] switch
            {
                "t" => MomentStyle.ShortTime,
                "T" => MomentStyle.LongTime,
                "d" => MomentStyle.ShortDate,
                "D" => MomentStyle.LongDate,
                "f" => MomentStyle.DateAndTime,
                "F" => MomentStyle.LongDateAndTime,
                "R" => MomentStyle.Relative,
                _ => null,
            };
            content = content[..colon];
        }

        bool isNumber = long.TryParse(
            content,
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out long seconds);
        return style is not null
            && isNumber
            && seconds >= DateTimeOffset.MinValue.ToUnixTimeSeconds()
            && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds()
                ? new TextPart.Moment(DateTimeOffset.FromUnixTimeSeconds(seconds), style.Value)
                : null;
    }

    private static TextPart.Link? ReadLink(ReadOnlySpan<char> text, out int length)
    {
        string? address = LinkReader.ReadAddress(text[1..], isEnclosed: true);
        length = (address?.Length ?? 0) + 2;
        return address is not null && length <= text.Length && text[length - 1] == '>'
            ? LinkReader.CreateUnnamed(address)
            : null;
    }
}
