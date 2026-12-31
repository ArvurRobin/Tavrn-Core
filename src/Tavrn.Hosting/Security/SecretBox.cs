using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace Tavrn.Hosting.Security;

/// <summary>
/// Encrypts secrets that have to be stored in the database but must be readable again, such as the setup of an
/// authenticator app. The key lies outside the database, so a stolen database alone does not reveal them.
/// </summary>
public sealed class SecretBox
{
    /// <summary>The length of the key.</summary>
    public const int KeyBytes = 32;

    private const int NonceBytes = 12;
    private const int TagBytes = 16;

    private readonly Secret _key;

    /// <param name="key">Stays with the caller, who wipes it when the program ends.</param>
    public SecretBox(Secret key)
    {
        _key = key;
    }

    /// <summary>Encrypts a secret.</summary>
    /// <param name="secret">What to protect.</param>
    /// <param name="purpose">
    /// Says what the secret belongs to, for example "authenticator of account 1234567". Only the same words open it
    /// again, so nobody can move it to another account inside the database.
    /// </param>
    public byte[] Seal(ReadOnlySpan<byte> secret, string purpose)
    {
        // Stored as: random number for the encryption, check value, encrypted secret.
        byte[] sealedSecret = new byte[NonceBytes + TagBytes + secret.Length];
        Span<byte> nonce = sealedSecret.AsSpan(0, NonceBytes);
        Span<byte> tag = sealedSecret.AsSpan(NonceBytes, TagBytes);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_key.Bytes, TagBytes);
        aes.Encrypt(nonce, secret, sealedSecret.AsSpan(NonceBytes + TagBytes), tag, Encoding.UTF8.GetBytes(purpose));
        return sealedSecret;
    }

    /// <summary>Decrypts a secret.</summary>
    /// <returns>False if the key or purpose is a different one, or if someone changed the stored bytes.</returns>
    public bool TryOpen(ReadOnlySpan<byte> sealedSecret, string purpose, [NotNullWhen(true)] out Secret? secret)
    {
        secret = null;
        if (sealedSecret.Length < NonceBytes + TagBytes)
        {
            return false;
        }

        ReadOnlySpan<byte> nonce = sealedSecret[..NonceBytes];
        ReadOnlySpan<byte> tag = sealedSecret.Slice(NonceBytes, TagBytes);
        ReadOnlySpan<byte> encrypted = sealedSecret[(NonceBytes + TagBytes)..];
        byte[] opened = new byte[encrypted.Length];

        using var aes = new AesGcm(_key.Bytes, TagBytes);
        try
        {
            aes.Decrypt(nonce, encrypted, tag, opened, Encoding.UTF8.GetBytes(purpose));
        }
        catch (AuthenticationTagMismatchException)
        {
            return false;
        }

        secret = new Secret(opened);
        return true;
    }
}
