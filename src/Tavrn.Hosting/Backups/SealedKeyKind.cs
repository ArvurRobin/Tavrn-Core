namespace Tavrn.Hosting.Backups;

/// <summary>What opens an encrypted file. The numbers are part of the format.</summary>
internal enum SealedKeyKind : byte
{
    StoredKey = 1,
    Password = 2,
}
