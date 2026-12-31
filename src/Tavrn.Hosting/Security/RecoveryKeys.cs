namespace Tavrn.Hosting.Security;

/// <summary>What a recovery file protects: everything needed to bring a lost machine back.</summary>
/// <param name="ProgramKey">Proves that the new machine is the same Node or Coordinator as the old one.</param>
/// <param name="BackupKeys">
/// Open the backups, the key in use first. Keys of older backups follow, for as long as such backups exist.
/// </param>
public sealed record RecoveryKeys(SigningKey ProgramKey, IReadOnlyList<Secret> BackupKeys) : IDisposable
{
    /// <summary>Wipes all keys from memory.</summary>
    public void Dispose()
    {
        ProgramKey.Dispose();
        foreach (Secret backupKey in BackupKeys)
        {
            backupKey.Dispose();
        }
    }
}
