using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text.Json;
using NSec.Cryptography;

namespace Tavrn.Hosting.Security;

/// <summary>
/// The file that brings a Node or Coordinator back after its machine is lost. The person running it keeps it
/// somewhere else, protected by a password.
/// </summary>
/// <remarks>
/// The password becomes a key through Argon2id, which makes trying many passwords slow and expensive. AES-256-GCM
/// then encrypts the keys and notices every change to the file.
/// </remarks>
public static class RecoveryFile
{
    private const string About =
        "Recovery file of a Tavrn Node or Network Coordinator. Keep it in a safe place away from that machine. "
        + "It can only be opened with the password chosen when it was created.";

    private const int CurrentVersion = 1;
    private const int SaltBytes = 16;
    private const int NonceBytes = 12;
    private const int TagBytes = 16;
    private const int KeyBytes = 32;

    // Real files have about 1 KB. The limit only stops a wrong file from filling the memory.
    private const int LargestFileBytes = 64 * 1024;

    // 64 MB of memory and 3 rounds, as RFC 9106 recommends for machines with little memory. That is more than for a
    // login, because an attacker who has the file can try passwords for years. These numbers belong to version 1
    // of the file: whoever changes them must raise the version.
    private static readonly PasswordBasedKeyDerivationAlgorithm s_argon2id =
        PasswordBasedKeyDerivationAlgorithm.Argon2id(new Argon2Parameters
        {
            DegreeOfParallelism = 1,
            MemorySize = 64 * 1024,
            NumberOfPasses = 3,
        });

    /// <summary>Creates the content of a new recovery file.</summary>
    /// <remarks>Takes about a tenth of a second and 64 MB of memory, on purpose.</remarks>
    public static byte[] Create(RecoveryKeys keys, string password, TimeProvider time)
    {
        // Whole seconds are enough, and they survive being written as text.
        var createdAt = DateTimeOffset.FromUnixTimeSeconds(time.GetUtcNow().ToUnixTimeSeconds());
        byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceBytes);
        byte[] tag = new byte[TagBytes];

        var content = RecoveryFileContent.From(keys);
        byte[] readable = JsonSerializer.SerializeToUtf8Bytes(content, RecoveryFileFormat.Default.RecoveryFileContent);
        byte[] encrypted = new byte[readable.Length];
        try
        {
            using Secret key = DeriveKey(password, salt);
            using var aes = new AesGcm(key.Bytes, TagBytes);
            aes.Encrypt(nonce, readable, encrypted, tag, DescribeForCheck(CurrentVersion, createdAt));
        }
        finally
        {
            content.Wipe();
            CryptographicOperations.ZeroMemory(readable);
        }

        var envelope = new RecoveryFileEnvelope(About, CurrentVersion, createdAt, salt, nonce, encrypted, tag);
        return JsonSerializer.SerializeToUtf8Bytes(envelope, RecoveryFileFormat.Default.RecoveryFileEnvelope);
    }

    /// <summary>Opens a recovery file with its password.</summary>
    /// <param name="file">The content of the file.</param>
    /// <param name="password">The password chosen when the file was created.</param>
    /// <param name="keys">The keys from the file. The caller wipes them.</param>
    /// <returns>Why the file cannot be opened, or that there is no problem.</returns>
    public static RecoveryFileProblem TryOpen(ReadOnlySpan<byte> file, string password, out RecoveryKeys? keys)
    {
        keys = null;
        RecoveryFileProblem problem = TryReadEnvelope(file, out RecoveryFileEnvelope? envelope);
        if (envelope is null)
        {
            return problem;
        }

        byte[] readable = new byte[envelope.Content.Length];
        try
        {
            using Secret key = DeriveKey(password, envelope.Salt);
            using var aes = new AesGcm(key.Bytes, TagBytes);
            byte[] description = DescribeForCheck(envelope.Version, envelope.CreatedAt);
            aes.Decrypt(envelope.Nonce, envelope.Content, envelope.Tag, readable, description);

            return TryReadKeys(readable, out keys) ? RecoveryFileProblem.None : RecoveryFileProblem.NotARecoveryFile;
        }
        catch (AuthenticationTagMismatchException)
        {
            return RecoveryFileProblem.WrongPasswordOrChanged;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(readable);
        }
    }

    private static RecoveryFileProblem TryReadEnvelope(ReadOnlySpan<byte> file, out RecoveryFileEnvelope? envelope)
    {
        envelope = null;
        if (file.Length > LargestFileBytes)
        {
            return RecoveryFileProblem.NotARecoveryFile;
        }

        RecoveryFileEnvelope? read;
        try
        {
            read = JsonSerializer.Deserialize(file, RecoveryFileFormat.Default.RecoveryFileEnvelope);
        }
        catch (JsonException)
        {
            return RecoveryFileProblem.NotARecoveryFile;
        }

        if (read?.Version > CurrentVersion)
        {
            return RecoveryFileProblem.MadeByNewerVersion;
        }

        bool isComplete = read is
        {
            Version: CurrentVersion,
            Salt.Length: SaltBytes,
            Nonce.Length: NonceBytes,
            Tag.Length: TagBytes,
        };

        if (!isComplete)
        {
            return RecoveryFileProblem.NotARecoveryFile;
        }

        envelope = read;
        return RecoveryFileProblem.None;
    }

    private static bool TryReadKeys(ReadOnlySpan<byte> readable, [NotNullWhen(true)] out RecoveryKeys? keys)
    {
        // The content was checked while decrypting, so it is exactly what Create has written.
        RecoveryFileContent content =
            JsonSerializer.Deserialize(readable, RecoveryFileFormat.Default.RecoveryFileContent)!;

        keys = SigningKey.TryImport(content.ProgramKey, out SigningKey? programKey)
            ? new RecoveryKeys(programKey, [.. content.BackupKeys.Select(key => new Secret([.. key]))])
            : null;

        content.Wipe();
        return keys is not null;
    }

    private static Secret DeriveKey(string password, byte[] salt)
    {
        return new Secret(s_argon2id.DeriveBytes(password, salt, KeyBytes));
    }

    /// <summary>The readable parts that nobody may change unnoticed. The encryption checks them as well.</summary>
    private static byte[] DescribeForCheck(int version, DateTimeOffset createdAt)
    {
        byte[] description = new byte[sizeof(int) + sizeof(long)];
        BinaryPrimitives.WriteInt32BigEndian(description, version);
        BinaryPrimitives.WriteInt64BigEndian(description.AsSpan(sizeof(int)), createdAt.ToUnixTimeSeconds());
        return description;
    }
}
