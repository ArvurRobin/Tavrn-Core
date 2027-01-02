# Formatting in messages

People format messages the way they know it from Discord. The marks are part of the text. Nodes store and send the text
as it was written, and every app turns it into what people see with `FormattedText` in
[Tavrn.Protocol.Formatting](../src/Tavrn.Protocol/Formatting/FormattedText.cs). So a message looks the same everywhere, and
what older apps do not know is still readable.

## Within a line

| Written | Shown |
| --- | --- |
| `**text**` | bold |
| `*text*` or `_text_` | italic |
| `__text__` | underlined |
| `~~text~~` | struck through |
| `\|\|text\|\|` | a spoiler, hidden until the reader clicks on it |
| `` `text` `` | code, in which nothing has a meaning. More backticks at both ends allow backticks inside. |
| `https://example.org` or `<https://example.org>` | a link |
| `[name](https://example.org)` | a link with a name |
| `<t:1776700800:R>` | a moment in the time zone of the reader |
| `<@1234567>`, `<@role:12>`, `<@group:34>`, `<@everyone>` | a mention |
| `<:party:123456>` | a custom emoji |
| `\*` | the character itself, without its meaning |

Styles can be combined, for example `***bold and italic***`.

The letter at the end of a moment chooses its form: `t` and `T` for the time without and with seconds, `d` and `D` for a
short and a long date, `f` and `F` for date and time without and with the weekday, and `R` for the distance, such as "in two
months". Without a letter, it is `f`.

## At the beginning of a line

| Written | Shown |
| --- | --- |
| `# text`, `## text`, `### text` | headings in three sizes |
| `-# text` | small, pale text |
| `- text` or `* text` | a list. Two spaces before it move it to the right, up to five times. |
| `1. text` | a list with numbers |
| `> text` | a quote |
| `>>> text` | a quote that goes on until the end of the message |

Three backticks begin and end a block of code. The word right after the first ones names the language, for the colours:

````
```csharp
Console.WriteLine("Hello");
```
````

## Rules

- Every text is valid. A mark without a partner is normal text, so nobody gets an error message.
- What looks like a mention inside of code notifies nobody.
- Only links that begin with `http://` or `https://` can be clicked. Others could start programs.
- The name of a link cannot be an address itself, because that could lead people to a wrong website. Apps show where a link
  with a name leads before they open it.
- Headings, lists, quotes and blocks of code that begin inside of a spoiler are not recognised, so that they cannot reveal
  a part of it. A style that began before a spoiler cannot end inside for the same reason.
- Quotes do not contain other quotes.
