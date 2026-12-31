using System.Security.Cryptography;
using System.Text;

namespace Tavrn.Hosting.Security;

/// <summary>
/// Proves that the person setting up a program controls its machine. Without it, the first stranger to open the
/// address of a fresh Node would become its Node Admin.
/// </summary>
public sealed class SetupCode
{
    // No I, L, O and U: the first three look like digits, and without U no rude words appear by chance.
    private const string Characters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    // 16 characters with 5 bits each: far too many possibilities to guess, even with millions of tries per second.
    private const int Length = 16;
    private const int GroupLength = 4;
    private const char Separator = '-';

    // Enough for the code with any spaces or hyphens a person may add.
    private const int LongestEntry = 64;

    private readonly string _code;

    private SetupCode(string code)
    {
        _code = code;
    }

    /// <summary>Creates a new random code.</summary>
    public static SetupCode Create()
    {
        return new SetupCode(RandomNumberGenerator.GetString(Characters, Length));
    }

    /// <summary>Returns the code in groups, for example "7K3M-Q0ZT-...". Only for the person who sets up.</summary>
    public string Reveal()
    {
        IEnumerable<string> groups = _code.Chunk(GroupLength).Select(group => new string(group));
        return string.Join(Separator, groups);
    }

    /// <summary>
    /// Tells whether someone entered this code. Small letters, spaces and letters that look like a digit are fine.
    /// </summary>
    public bool Matches(string? entered)
    {
        if (entered is null || entered.Length > LongestEntry)
        {
            return false;
        }

        // Takes the same time for every wrong code, so the time does not tell how much of it was right.
        byte[] expected = Encoding.UTF8.GetBytes(_code);
        byte[] actual = Encoding.UTF8.GetBytes(Tidy(entered));
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    /// <summary>Always "hidden", so that the code cannot be written somewhere by accident.</summary>
    public override string ToString()
    {
        return "hidden";
    }

    private static string Tidy(string entered)
    {
        var tidy = new StringBuilder(entered.Length);
        foreach (char character in entered.ToUpperInvariant())
        {
            if (character != Separator && !char.IsWhiteSpace(character))
            {
                tidy.Append(ReadLookAlike(character));
            }
        }

        return tidy.ToString();
    }

    private static char ReadLookAlike(char character)
    {
        return character switch
        {
            'O' => '0',
            'I' or 'L' => '1',
            _ => character,
        };
    }
}
