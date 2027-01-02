using System.Globalization;
using System.Text;

namespace Tavrn.Protocol.Formatting;

/// <summary>Divides a text into paragraphs, headings, lists, quotes and blocks of code.</summary>
internal sealed class BlockReader
{
    private const string CodeMark = "```";
    private const string SpoilerMark = "||";
    private const string QuoteMark = "> ";
    private const string LongQuoteMark = ">>> ";
    private const int DeepestList = 5;
    private const int LongestLanguage = 20;

    private readonly string _text;
    private readonly bool _isInQuote;
    private readonly int _lastSpoilerMark;
    private readonly List<TextBlock> _blocks = [];

    // Normal text that was read, but belongs to no block yet.
    private readonly StringBuilder _paragraph = new();
    private bool _isInSpoiler;
    private bool _hasCodeEnd = true;
    private int _position;

    public BlockReader(string text, bool isInQuote)
    {
        _text = text;
        _isInQuote = isInQuote;
        _lastSpoilerMark = text.LastIndexOf(SpoilerMark, StringComparison.Ordinal);
    }

    public IReadOnlyList<TextBlock> ReadAll()
    {
        while (_position < _text.Length)
        {
            bool isLineStart = _position == 0 || _text[_position - 1] == '\n';

            // A spoiler over several lines hides everything up to its end. If a heading or a list began inside, the
            // rest would become visible.
            if (_isInSpoiler && _position <= _lastSpoilerMark)
            {
                ReadPlainLine(mayHaveCode: false);
            }
            else if (!isLineStart || !(TryReadQuote() || TryReadMarkedLine()))
            {
                ReadPlainLine(mayHaveCode: true);
            }
        }

        FinishParagraph();
        return _blocks;
    }

    private bool TryReadQuote()
    {
        if (_isInQuote)
        {
            return false;
        }

        if (StartsWith(LongQuoteMark))
        {
            AddQuote(_text[(_position + LongQuoteMark.Length)..]);
            _position = _text.Length;
            return true;
        }

        if (!StartsWith(QuoteMark))
        {
            return false;
        }

        var lines = new List<string>();
        while (_position < _text.Length && StartsWith(QuoteMark))
        {
            lines.Add(TakeLine()[QuoteMark.Length..]);
        }

        AddQuote(string.Join('\n', lines));
        return true;
    }

    /// <summary>Reads a heading, a small text or a line of a list.</summary>
    private bool TryReadMarkedLine()
    {
        ReadOnlySpan<char> line = _text.AsSpan(_position, FindLineEnd() - _position);
        ReadOnlySpan<char> content = line.TrimStart(' ');
        int spaces = line.Length - content.Length;
        int space = content.IndexOf(' ');
        if (space <= 0 || content[space..].IsWhiteSpace())
        {
            return false;
        }

        ReadOnlySpan<char> mark = content[..space];
        string text = content[(space + 1)..].Trim().ToString();
        TextBlock? block = mark switch
        {
            "#" or "##" or "###" when spaces == 0 => new TextBlock.Heading(mark.Length, LineReader.Read(text)),
            "-#" when spaces == 0 => new TextBlock.SmallText(LineReader.Read(text)),
            "-" or "*" => new TextBlock.ListLine(FindDepth(spaces), Number: null, LineReader.Read(text)),
            _ when TryReadNumber(mark, out int number) =>
                new TextBlock.ListLine(FindDepth(spaces), number, LineReader.Read(text)),
            _ => null,
        };
        if (block is null)
        {
            return false;
        }

        FinishParagraph();
        _blocks.Add(block);
        TakeLine();
        return true;
    }

    private void ReadPlainLine(bool mayHaveCode)
    {
        int lineEnd = FindLineEnd();
        int code = mayHaveCode ? _text.IndexOf(CodeMark, _position, lineEnd - _position, StringComparison.Ordinal) : -1;
        if (code >= 0 && _hasCodeEnd && !IsEscaped(code) && !WouldOpenSpoiler(code))
        {
            int codeStart = code + CodeMark.Length;
            int codeEnd = _text.IndexOf(CodeMark, codeStart, StringComparison.Ordinal);
            _hasCodeEnd = codeEnd >= 0;
            if (_hasCodeEnd && !string.IsNullOrWhiteSpace(_text[codeStart..codeEnd]))
            {
                AddToParagraph(_text[_position..code]);
                AddCode(_text[codeStart..codeEnd]);
                _position = codeEnd + CodeMark.Length;
                SkipLineBreak();
                return;
            }
        }

        // The line break is part of the paragraph.
        int next = Math.Min(lineEnd + 1, _text.Length);
        AddToParagraph(_text[_position..next]);
        _position = next;
    }

    /// <summary>Tells whether code at this place lies in a spoiler that begins on the same line.</summary>
    private bool WouldOpenSpoiler(int end)
    {
        return _lastSpoilerMark > end && CountSpoilerMarks(_text.AsSpan(_position, end - _position)) % 2 == 1;
    }

    private void AddToParagraph(string text)
    {
        _paragraph.Append(text);
        if (CountSpoilerMarks(text) % 2 == 1)
        {
            _isInSpoiler = !_isInSpoiler;
        }
    }

    private static int CountSpoilerMarks(ReadOnlySpan<char> text)
    {
        return text.Count(SpoilerMark);
    }

    private bool IsEscaped(int position)
    {
        return position > 0 && _text[position - 1] == '\\';
    }

    private void AddQuote(string text)
    {
        FinishParagraph();
        _blocks.Add(new TextBlock.Quote(new BlockReader(text, isInQuote: true).ReadAll()));
    }

    private void AddCode(string code)
    {
        FinishParagraph();
        string language = "";
        int lineEnd = code.IndexOf('\n');
        if (lineEnd >= 0 && IsLanguage(code.AsSpan(0, lineEnd)))
        {
            language = code[..lineEnd].ToLowerInvariant();
            code = code[(lineEnd + 1)..];
        }

        code = code.StartsWith('\n') ? code[1..] : code;
        _blocks.Add(new TextBlock.CodeBlock(language, code.EndsWith('\n') ? code[..^1] : code));
    }

    private static bool IsLanguage(ReadOnlySpan<char> word)
    {
        foreach (char letter in word)
        {
            if (!char.IsAsciiLetterOrDigit(letter) && letter is not ('+' or '-' or '#' or '.' or '_'))
            {
                return false;
            }
        }

        return word.Length is > 0 and <= LongestLanguage;
    }

    /// <summary>Reads the number of a line such as "3. Third".</summary>
    private static bool TryReadNumber(ReadOnlySpan<char> mark, out int number)
    {
        number = 0;

        // More digits would be a year or another number at the end of a sentence.
        return mark.Length is >= 2 and <= 4
            && mark[^1] == '.'
            && int.TryParse(mark[..^1], NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }

    private static int FindDepth(int spaces)
    {
        return Math.Min(spaces / 2, DeepestList);
    }

    private void FinishParagraph()
    {
        string text = _paragraph.ToString();
        _paragraph.Clear();
        _isInSpoiler = false;

        // The breaks around it are only there because the blocks begin on lines of their own.
        text = text.EndsWith('\n') ? text[..^1] : text;
        if (text != "")
        {
            _blocks.Add(new TextBlock.Paragraph(LineReader.Read(text)));
        }
    }

    private bool StartsWith(string mark)
    {
        return string.CompareOrdinal(_text, _position, mark, 0, mark.Length) == 0;
    }

    private int FindLineEnd()
    {
        int end = _text.IndexOf('\n', _position);
        return end < 0 ? _text.Length : end;
    }

    private string TakeLine()
    {
        int end = FindLineEnd();
        string line = _text[_position..end];
        _position = Math.Min(end + 1, _text.Length);
        return line;
    }

    private void SkipLineBreak()
    {
        if (_position < _text.Length && _text[_position] == '\n')
        {
            _position++;
        }
    }
}
