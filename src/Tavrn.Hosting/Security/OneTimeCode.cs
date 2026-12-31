using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace Tavrn.Hosting.Security;

/// <summary>
/// A random code that a person types in once. The setup code proves that the person controls the machine, a
/// backup code replaces a lost second factor, and an invitation allows to sign up.
/// </summary>
public sealed class OneTimeCode
{
    // No I, L, O and U: the first three look like digits, and without U no rude words appear by chance.
    private const string Characters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    // 16 characters with 5 bits each: far too many possibilities to guess, even with millions of tries per second.
    private const int Length = 16;
    private const int GroupLength = 4;
    private const char Separator = '-';

    // Enough for the code with any spaces or hyphens a person may add.
    private const int LongestEntry = 64;

    private static readonly SearchValues<char> s_characters = SearchValues.Create(Characters);

    private readonly string _code;

    private OneTimeCode(string code)
    {
        _code = code;
    }

    /// <summary>Creates a new random code.</summary>
    public static OneTimeCode Create()
    {
        return new OneTimeCode(RandomNumberGenerator.GetString(Characters, Length));
    }

    /// <summary>Returns the code in groups, for example "7K3M-Q0ZT-...". Only for the person it is meant for.</summary>
    public string Reveal()
    {
        IEnumerable<string> groups = _code.Chunk(GroupLength).Select(group => new string(group));
        return string.Join(Separator, groups);
    }

    /// <summary>
    /// Returns what is stored of a code that must still work after a restart. The code cannot be read from it, and
    /// is too long to be found by trying. That is why a fast hash is enough here, unlike for passwords.
    /// </summary>
    public byte[] Hash()
    {
        return SHA256.HashData(Encoding.UTF8.GetBytes(_code));
    }

    /// <summary>
    /// Reads a code that someone entered. Small letters, spaces and letters that look like a digit are fine.
    /// </summary>
    /// <returns>False if it cannot be a code. True only says that it looks like one.</returns>
    public static bool TryRead(string? entered, [NotNullWhen(true)] out OneTimeCode? code)
    {
        code = null;
        if (entered is null || entered.Length > LongestEntry)
        {
            return false;
        }

        string tidy = Tidy(entered);
        if (tidy.Length != Length || tidy.AsSpan().ContainsAnyExcept(s_characters))
        {
            return false;
        }

        code = new OneTimeCode(tidy);
        return true;
    }

    /// <summary>Tells whether someone entered this code. As forgiving as <see cref="TryRead"/>.</summary>
    public bool Matches(string? entered)
    {
        // Takes the same time for every wrong code, so the time does not tell how much of it was right.
        return TryRead(entered, out OneTimeCode? code)
            && CryptographicOperations.FixedTimeEquals(code.Hash(), Hash());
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
