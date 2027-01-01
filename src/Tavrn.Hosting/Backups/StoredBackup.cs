namespace Tavrn.Hosting.Backups;

/// <summary>A backup in the folder.</summary>
/// <param name="Path">The full path of the file.</param>
/// <param name="CreatedAt">The moment that it shows, to the second.</param>
/// <param name="SizeBytes">The size of the file.</param>
public sealed record StoredBackup(string Path, DateTimeOffset CreatedAt, long SizeBytes);
