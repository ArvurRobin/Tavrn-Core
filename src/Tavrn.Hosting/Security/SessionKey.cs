using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace Tavrn.Hosting.Security;

/// <summary>
/// The random key that a device receives when someone logs in. Whoever has it is logged in, so the program itself only
/// stores its hash.
/// </summary>
public sealed class SessionKey
{
    private const int LengthBytes = 32;
    private const int TextLength = 43;

    private readonly byte[] _bytes;

    private SessionKey(byte[] bytes)
    {
        _bytes = bytes;
    }

    /// <summary>Creates a new random key.</summary>
    public static SessionKey Create()
    {
        return new SessionKey(RandomNumberGenerator.GetBytes(LengthBytes));
    }

    /// <summary>Reads a key that a device has sent.</summary>
    /// <returns>False if it cannot be a key. True only says that it looks like one.</returns>
    public static bool TryRead(string? text, [NotNullWhen(true)] out SessionKey? key)
    {
        key = null;
        if (text?.Length != TextLength || !Base64Url.IsValid(text, out int length) || length != LengthBytes)
        {
            return false;
        }

        key = new SessionKey(Base64Url.DecodeFromChars(text));
        return true;
    }

    /// <summary>Returns the key as text that fits into web requests. Only for the device it belongs to.</summary>
    public string Reveal()
    {
        return Base64Url.EncodeToString(_bytes);
    }

    /// <summary>
    /// Returns what is stored. The key cannot be read from it, and is too long to be found by trying. That is why a
    /// fast hash is enough here, unlike for passwords.
    /// </summary>
    public byte[] Hash()
    {
        return SHA256.HashData(_bytes);
    }

    /// <summary>Always "hidden", so that the key cannot be written somewhere by accident.</summary>
    public override string ToString()
    {
        return "hidden";
    }
}
