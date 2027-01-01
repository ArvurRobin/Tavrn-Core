namespace Tavrn.Hosting.Backups;

/// <summary>Says what is in a backup. It is the first part of the file, and encrypted like the rest.</summary>
/// <param name="FormatVersion">How the parts are arranged.</param>
/// <param name="Program">Which program made it, for example "tavrn-node".</param>
/// <param name="ProgramId">The permanent ID of the Node or Coordinator.</param>
/// <param name="ProgramVersion">The version of the program, for people.</param>
/// <param name="SchemaVersion">The newest schema change in the database. An older program cannot use it.</param>
/// <param name="CreatedAt">The moment that the backup shows.</param>
/// <param name="NewestDeletion">
/// The number of the newest entry in the program's list of deletions. Later ones have to be repeated after restoring.
/// </param>
public sealed record BackupManifest(
    int FormatVersion,
    string Program,
    string ProgramId,
    string ProgramVersion,
    long SchemaVersion,
    DateTimeOffset CreatedAt,
    long NewestDeletion)
{
    /// <summary>The format that this version writes, and the newest that it reads.</summary>
    public const int CurrentFormat = 1;
}
