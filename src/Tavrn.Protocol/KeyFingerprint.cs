using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Tavrn.Protocol;

/// <summary>
/// A short form of a Node's public key. An app remembers it, and refuses to connect if someone else answers in place of
/// the Node. It is no secret.
/// </summary>
public readonly record struct KeyFingerprint
{
    private const int TextLength = 64;

    private KeyFingerprint(string text)
    {
        Text = text;
    }

    /// <summary>64 characters: SHA-256 in hexadecimal, in small letters.</summary>
    public string Text { get; }

    /// <param name="publicKey">The public key in the usual format (SubjectPublicKeyInfo).</param>
    public static KeyFingerprint From(ReadOnlySpan<byte> publicKey)
    {
        return new KeyFingerprint(Convert.ToHexStringLower(SHA256.HashData(publicKey)));
    }

    /// <summary>Returns the fingerprint of the key with which the owner of this certificate proves itself.</summary>
    public static KeyFingerprint From(X509Certificate2 certificate)
    {
        return From(certificate.PublicKey.ExportSubjectPublicKeyInfo());
    }

    /// <summary>Reads a fingerprint that was stored or entered.</summary>
    /// <returns>False if it is not in the right form.</returns>
    public static bool TryParse(string? text, [NotNullWhen(true)] out KeyFingerprint? fingerprint)
    {
        string? tidy = text?.Trim().ToLowerInvariant();
        fingerprint = tidy?.Length == TextLength && tidy.All(char.IsAsciiHexDigitLower)
            ? new KeyFingerprint(tidy)
            : null;
        return fingerprint is not null;
    }

    /// <summary>Returns the 64 characters.</summary>
    public override string ToString()
    {
        return Text;
    }
}
