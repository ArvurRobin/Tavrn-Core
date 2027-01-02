namespace Tavrn.Protocol.Formatting;

/// <summary>Finds links to websites. Other kinds of links could start programs, so they stay normal text.</summary>
internal sealed class LinkReader
{
    private const string Separator = "](";

    private static readonly string[] s_starts = ["https://", "http://"];

    private readonly string _text;

    // The next place where a name ends and its address begins, and the address there. It is kept, because a text can
    // have thousands of opening brackets before it.
    private int _separator = -1;
    private string? _address;

    public LinkReader(string text)
    {
        _text = text;
    }

    public static TextPart.Link CreateUnnamed(string address)
    {
        return new TextPart.Link(address, [new TextPart.Plain(address)]);
    }

    /// <summary>Reads an address at the beginning of the text.</summary>
    /// <param name="text">Ends with the message.</param>
    /// <param name="isEnclosed">Whether marks show where it ends. Otherwise, a dot at its end belongs to the sentence.
    /// </param>
    /// <returns>Nothing if there is none.</returns>
    public static string? ReadAddress(ReadOnlySpan<char> text, bool isEnclosed)
    {
        int start = 0;
        foreach (string candidate in s_starts)
        {
            if (text.StartsWith(candidate, StringComparison.OrdinalIgnoreCase))
            {
                start = candidate.Length;
            }
        }

        if (start == 0)
        {
            return null;
        }

        int end = start;
        int openBrackets = 0;
        while (end < text.Length && !IsEnd(text, end))
        {
            if (text[end] == ')' && --openBrackets < 0)
            {
                // It closes a bracket that stands before the address.
                break;
            }

            openBrackets += text[end] == '(' ? 1 : 0;
            end++;
        }

        ReadOnlySpan<char> address = text[..end];
        if (!isEnclosed)
        {
            address = address.TrimEnd(".,:;!?'\"*_~");
        }

        return address.Length > start ? address.ToString() : null;
    }

    /// <summary>Reads a link with a name, such as "[name](https://example.org)".</summary>
    /// <param name="start">Where its opening bracket stands.</param>
    /// <param name="name">What stands in the brackets.</param>
    /// <param name="address">Where it leads.</param>
    /// <param name="end">What comes after it.</param>
    public bool TryReadNamed(int start, out string name, out string address, out int end)
    {
        (name, address, end) = ("", "", start);
        if (_separator < start)
        {
            FindSeparator(start);
        }

        // Only the closest opening bracket belongs to it.
        if (_address is null || _text.AsSpan(start + 1, _separator - start - 1).Contains('['))
        {
            return false;
        }

        name = _text[(start + 1).._separator];
        address = _address;
        end = _separator + Separator.Length + address.Length + 1;

        // A name that looks like another address is a well-known trick to lead people to a wrong website.
        return !string.IsNullOrWhiteSpace(name) && !name.Contains("://", StringComparison.Ordinal);
    }

    private static bool IsEnd(ReadOnlySpan<char> text, int position)
    {
        char letter = text[position];
        return char.IsWhiteSpace(letter)
            || letter is '<' or '>' or '`'
            || text[position..].StartsWith("||", StringComparison.Ordinal)
            || text[position..].StartsWith(Separator, StringComparison.Ordinal);
    }

    private void FindSeparator(int start)
    {
        _separator = _text.IndexOf(Separator, start, StringComparison.Ordinal);
        _address = null;
        if (_separator < 0)
        {
            // There will never be one, so nobody has to look again.
            _separator = int.MaxValue;
            return;
        }

        int addressStart = _separator + Separator.Length;
        string? address = ReadAddress(_text.AsSpan(addressStart), isEnclosed: true);
        int end = addressStart + (address?.Length ?? 0);
        _address = end < _text.Length && _text[end] == ')' ? address : null;
    }
}
