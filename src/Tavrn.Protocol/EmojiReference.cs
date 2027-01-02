using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Tavrn.Protocol;

/// <summary>A custom emoji the way it stands in texts and reactions, for example "&lt;:party:123456&gt;".</summary>
/// <param name="Name">What people type and see.</param>
/// <param name="ItemId">Which item it is.</param>
public sealed partial record EmojiReference(string Name, long ItemId)
{
    /// <summary>The longest name of a custom emoji.</summary>
    public const int LongestName = 32;

    private const int ShortestName = 2;

    /// <summary>Tells whether a custom emoji can have this name.</summary>
    public static bool IsNameAllowed(string name)
    {
        return name.Length is >= ShortestName and <= LongestName
            && name.All(letter => char.IsAsciiLetterOrDigit(letter) || letter == '_');
    }

    /// <summary>Reads a text that is one reference and nothing else.</summary>
    public static bool TryParse(string text, [NotNullWhen(true)] out EmojiReference? emoji)
    {
        Match match = Pattern().Match(text);
        emoji = match.Success && match.Length == text.Length ? Read(match) : null;
        return emoji is not null;
    }

    /// <summary>Returns all references in a text, in their order. The same one can come several times.</summary>
    public static IEnumerable<EmojiReference> FindAll(string text)
    {
        // Nearly no message has one, and this check is much faster than the search for the pattern.
        return text.Contains("<:", StringComparison.Ordinal)
            ? Pattern().Matches(text).Select(Read).OfType<EmojiReference>()
            : [];
    }

    /// <summary>Returns the text that stands for the emoji.</summary>
    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"<:{Name}:{ItemId}>");
    }

    /// <returns>Nothing if the number is too large for an ID.</returns>
    private static EmojiReference? Read(Match match)
    {
        return long.TryParse(match.Groups["id"].ValueSpan, CultureInfo.InvariantCulture, out long id)
            ? new EmojiReference(match.Groups["name"].Value, id)
            : null;
    }

    [GeneratedRegex("<:(?<name>[A-Za-z0-9_]{2,32}):(?<id>[1-9][0-9]{0,18})>")]
    private static partial Regex Pattern();
}
