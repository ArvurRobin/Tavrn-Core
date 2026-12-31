using System.Security.Cryptography;

namespace Tavrn.Hosting.Security;

/// <summary>The keys the way they are written inside the encrypted part of a recovery file.</summary>
/// <param name="ProgramKey">The key pair in PKCS #8 format.</param>
/// <param name="BackupKeys">The key in use first.</param>
internal sealed record RecoveryFileContent(byte[] ProgramKey, byte[][] BackupKeys)
{
    public static RecoveryFileContent From(RecoveryKeys keys)
    {
        using Secret programKey = keys.ProgramKey.Export();
        byte[][] backupKeys = [.. keys.BackupKeys.Select(key => key.Bytes.ToArray())];
        return new RecoveryFileContent(programKey.Bytes.ToArray(), backupKeys);
    }

    /// <summary>Overwrites the keys in memory.</summary>
    public void Wipe()
    {
        CryptographicOperations.ZeroMemory(ProgramKey);
        foreach (byte[] backupKey in BackupKeys)
        {
            CryptographicOperations.ZeroMemory(backupKey);
        }
    }
}
