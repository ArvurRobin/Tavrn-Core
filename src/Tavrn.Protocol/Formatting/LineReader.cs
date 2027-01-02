using System.Text;

namespace Tavrn.Protocol.Formatting;

/// <summary>Reads what can stand within lines: styles, code, links, mentions, custom emojis and moments.</summary>
internal sealed class LineReader
{
    private const string Spoiler = "||";

    private readonly string _text;
    private readonly bool _isInLink;
    private readonly LinkReader _links;
    private readonly StringBuilder _plain = new();
    private readonly List<TextPart> _finished = [];

    // At most one of each mark, so there are never more than a few.
    private readonly List<OpenStyle> _open = [];

    // Numbers of backticks for which the rest of the text has no closing ones.
    private readonly HashSet<int> _missingCodeEnds = [];
    private int _position;

    private LineReader(string text, bool isInLink)
    {
        _text = text;
        _isInLink = isInLink;
        _links = new LinkReader(text);
    }

    private List<TextPart> Target => _open.Count > 0 ? _open[^1].Parts : _finished;

    public static IReadOnlyList<TextPart> Read(string text, bool isInLink = false)
    {
        return new LineReader(text, isInLink).ReadAll();
    }

    private List<TextPart> ReadAll()
    {
        while (_position < _text.Length)
        {
            if (!TryReadMark())
            {
                _plain.Append(_text[_position]);
                _position++;
            }
        }

        while (_open.Count > 0)
        {
            GiveUpLast();
        }

        FinishPlain();
        return JoinPlain(_finished);
    }

    private bool TryReadMark()
    {
        switch (_text[_position])
        {
            case '\\':
                return TryReadEscaped();

            case '`':
                return TryReadCode();

            case '<':
                TextPart? special = SpecialReader.Read(_text.AsSpan(_position), out int length);
                return special is not null && !(_isInLink && special is TextPart.Link) && Add(special, length);

            case '[':
                return !_isInLink && TryReadNamedLink();

            case 'h' or 'H':
                return !_isInLink && TryReadLink();

            case '*' or '_' or '~' or '|':
                ReadStyles();
                return true;

            default:
                return false;
        }
    }

    /// <summary>A backslash takes the meaning of the character after it.</summary>
    private bool TryReadEscaped()
    {
        if (_position + 1 >= _text.Length || !char.IsAscii(_text[_position + 1])
            || !(char.IsPunctuation(_text[_position + 1]) || char.IsSymbol(_text[_position + 1])))
        {
            return false;
        }

        _plain.Append(_text[_position + 1]);
        _position += 2;
        return true;
    }

    /// <summary>Code ends with as many backticks as it begins with, so it can contain some itself.</summary>
    private bool TryReadCode()
    {
        int count = CountFrom(_position);
        int start = _position + count;
        int end = _missingCodeEnds.Contains(count) ? -1 : FindCodeEnd(start, count);
        if (end < 0)
        {
            _missingCodeEnds.Add(count);
            _plain.Append('`', count);
            _position = start;
            return true;
        }

        string code = _text[start..end];

        // A space at both ends makes it possible to show a backtick there.
        bool isPadded = code.Length > 2 && code[0] == ' ' && code[^1] == ' ' && !string.IsNullOrWhiteSpace(code);
        return Add(new TextPart.Code(isPadded ? code[1..^1] : code), end + count - _position);
    }

    private int FindCodeEnd(int start, int count)
    {
        int position = _text.IndexOf('`', start);
        while (position >= 0)
        {
            int found = CountFrom(position);
            if (found == count)
            {
                return position;
            }

            position = _text.IndexOf('`', position + found);
        }

        return -1;
    }

    private bool TryReadNamedLink()
    {
        if (!_links.TryReadNamed(_position, out string name, out string address, out int end))
        {
            return false;
        }

        return Add(new TextPart.Link(address, Read(name, isInLink: true)), end - _position);
    }

    private bool TryReadLink()
    {
        // Not in the middle of a word.
        string? address = _position > 0 && char.IsLetterOrDigit(_text[_position - 1])
            ? null
            : LinkReader.ReadAddress(_text.AsSpan(_position), isEnclosed: false);
        return address is not null && Add(LinkReader.CreateUnnamed(address), address.Length);
    }

    /// <summary>Reads a row of the same character, which can open and close several styles.</summary>
    private void ReadStyles()
    {
        char letter = _text[_position];
        int count = CountFrom(_position);
        char before = _position > 0 ? _text[_position - 1] : ' ';
        char after = _position + count < _text.Length ? _text[_position + count] : ' ';
        _position += count;
        if (!HasMeaning(letter, count))
        {
            _plain.Append(letter, count);
            return;
        }

        while (count > 0)
        {
            string mark = ChooseMark(letter, count);
            ReadStyle(mark, before, after);
            count -= mark.Length;
        }
    }

    private bool HasMeaning(char letter, int count)
    {
        return letter switch
        {
            '*' or '_' => count <= 3,

            // Four are the end of one spoiler and the beginning of the next.
            '|' => count == 2 || (count == 4 && FindOpen(Spoiler) >= 0),
            _ => count == 2,
        };
    }

    private string ChooseMark(char letter, int count)
    {
        string once = letter.ToString();
        bool isSingle = count == 1 || (count == 3 && _open.Count > 0 && _open[^1].Mark == once);
        return isSingle ? once : once + once;
    }

    private void ReadStyle(string mark, char before, char after)
    {
        int open = FindOpen(mark);
        bool canOpen = CanOpen(mark, before, after);
        if (open >= 0 && CanClose(mark, open, before, after))
        {
            Close(open);
            return;
        }

        if (open >= 0 && canOpen && open == _open.Count - 1)
        {
            // The former mark has no partner, as in "5 *4 and *important*".
            GiveUpLast();
            open = -1;
        }

        if (open < 0 && canOpen)
        {
            FinishPlain();
            _open.Add(new OpenStyle(mark, FindStyle(mark)));
            return;
        }

        _plain.Append(mark);
    }

    private static bool CanOpen(string mark, char before, char after)
    {
        // Otherwise, names_with_underscores would become italic.
        return mark == Spoiler || (!char.IsWhiteSpace(after) && (mark[0] != '_' || !char.IsLetterOrDigit(before)));
    }

    private bool CanClose(string mark, int open, char before, char after)
    {
        bool isEmpty = open == _open.Count - 1 && _plain.Length == 0 && _open[open].Parts.Count == 0;
        if (isEmpty || mark == Spoiler)
        {
            return !isEmpty;
        }

        // A style that begins outside of a spoiler cannot end inside, because that would reveal the hidden text.
        return !char.IsWhiteSpace(before)
            && (mark[0] != '_' || !char.IsLetterOrDigit(after))
            && FindOpen(Spoiler) <= open;
    }

    private static TextStyle FindStyle(string mark)
    {
        return mark switch
        {
            "**" => TextStyle.Bold,
            "__" => TextStyle.Underline,
            "~~" => TextStyle.Strikethrough,
            Spoiler => TextStyle.Spoiler,
            _ => TextStyle.Italic,
        };
    }

    private int FindOpen(string mark)
    {
        return _open.FindIndex(style => style.Mark == mark);
    }

    private void Close(int open)
    {
        while (_open.Count > open + 1)
        {
            GiveUpLast();
        }

        FinishPlain();
        OpenStyle closed = _open[^1];
        _open.RemoveAt(open);
        Target.Add(new TextPart.Styled(closed.Style, JoinPlain(closed.Parts)));
    }

    /// <summary>Turns the mark that was opened last back into normal text.</summary>
    private void GiveUpLast()
    {
        FinishPlain();
        OpenStyle last = _open[^1];
        _open.RemoveAt(_open.Count - 1);
        Target.Add(new TextPart.Plain(last.Mark));
        Target.AddRange(last.Parts);
    }

    private bool Add(TextPart part, int length)
    {
        FinishPlain();
        Target.Add(part);
        _position += length;
        return true;
    }

    private void FinishPlain()
    {
        if (_plain.Length > 0)
        {
            Target.Add(new TextPart.Plain(_plain.ToString()));
            _plain.Clear();
        }
    }

    /// <summary>
    /// Joins normal text that follows each other, so that apps get as few parts as possible. It happens once at the
    /// end, because a text can have thousands of marks without a partner.
    /// </summary>
    private static List<TextPart> JoinPlain(List<TextPart> parts)
    {
        var joined = new List<TextPart>();
        int position = 0;
        while (position < parts.Count)
        {
            int end = position;
            while (end < parts.Count && parts[end] is TextPart.Plain)
            {
                end++;
            }

            if (end - position > 1)
            {
                IEnumerable<string> texts = parts[position..end].Cast<TextPart.Plain>().Select(plain => plain.Text);
                joined.Add(new TextPart.Plain(string.Concat(texts)));
                position = end;
                continue;
            }

            joined.Add(parts[position]);
            position++;
        }

        return joined;
    }

    /// <summary>Counts how often the character at this place repeats.</summary>
    private int CountFrom(int position)
    {
        int end = position + 1;
        while (end < _text.Length && _text[end] == _text[position])
        {
            end++;
        }

        return end - position;
    }
}
