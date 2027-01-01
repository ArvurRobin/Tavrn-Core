using System.Buffers.Binary;
using System.Security.Cryptography;
using Tavrn.Hosting.Security;

namespace Tavrn.Hosting.Backups;

/// <summary>
/// How backups are encrypted: in pieces, so that a file of any size needs little memory, and so that changing, swapping
/// or cutting off pieces is noticed.
/// </summary>
/// <remarks>
/// This is the established "STREAM" way, which age and Google's Tink use as well: every file has its own key, made with
/// HKDF from the actual key and a random salt. AES-256-GCM seals each piece of 64 KB. Its nonce is the number of the
/// piece, and a mark that only the last piece has.
/// </remarks>
internal static class SealedFile
{
    public const int PieceBytes = 64 * 1024;
    public const int TagBytes = 16;
    public const int NonceBytes = 12;
    public const int HeaderBytes = 41;

    private const int FileKeyBytes = 32;
    private const int KindPosition = 8;
    private const int SaltPosition = 9;

    /// <summary>The last character is the version of this format.</summary>
    private static ReadOnlySpan<byte> Mark => "TavrnBk1"u8;

    /// <summary>Creates the readable beginning of a new file.</summary>
    public static byte[] CreateHeader(SealedKeyKind kind)
    {
        byte[] header = new byte[HeaderBytes];
        Mark.CopyTo(header);
        header[KindPosition] = (byte)kind;
        RandomNumberGenerator.Fill(header.AsSpan(SaltPosition));
        return header;
    }

    /// <summary>Returns what opens the file, or nothing if it is something else.</summary>
    public static SealedKeyKind? ReadKind(ReadOnlySpan<byte> header)
    {
        if (header.Length != HeaderBytes || !header.StartsWith(Mark))
        {
            return null;
        }

        var kind = (SealedKeyKind)header[KindPosition];
        return Enum.IsDefined(kind) ? kind : null;
    }

    /// <summary>Makes the key of one file from a stored key.</summary>
    public static Secret DeriveKey(Secret key, ReadOnlySpan<byte> header)
    {
        byte[] fileKey = new byte[FileKeyBytes];
        HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            key.Bytes,
            fileKey,
            header[SaltPosition..],
            header[..SaltPosition]);
        return new Secret(fileKey);
    }

    /// <summary>Makes the key of one file from a password.</summary>
    public static Secret DeriveKey(string password, ReadOnlySpan<byte> header)
    {
        using Secret key = PasswordKey.Derive(password, header.Slice(SaltPosition, PasswordKey.SaltBytes));
        return DeriveKey(key, header);
    }

    /// <summary>Returns the nonce of a piece. No two pieces of a file have the same.</summary>
    public static void WriteNonce(Span<byte> nonce, uint piece, bool isLast)
    {
        nonce.Clear();
        BinaryPrimitives.WriteUInt32BigEndian(nonce[(NonceBytes - sizeof(uint) - 1)..], piece);
        nonce[^1] = isLast ? (byte)1 : (byte)0;
    }
}
