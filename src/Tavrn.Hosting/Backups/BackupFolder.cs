using System.Globalization;

namespace Tavrn.Hosting.Backups;

/// <summary>The folder with the backups of one program. Other files in it are never touched.</summary>
public sealed class BackupFolder
{
    /// <summary>What the name of a backup ends with.</summary>
    public const string Extension = ".tavrn-backup";

    internal const string UnfinishedExtension = ".new";

    private const string TimeFormat = "yyyyMMdd'T'HHmmss'Z'";

    private readonly string _prefix;

    /// <param name="path">The full path. The folder is created with the first backup.</param>
    /// <param name="program">Lower case with hyphens, for example "tavrn-node". The names begin with it.</param>
    public BackupFolder(string path, string program)
    {
        Path = path;
        _prefix = program + "-";
    }

    /// <summary>The full path.</summary>
    public string Path { get; }

    /// <summary>Returns where a backup of this moment belongs.</summary>
    public string PathFor(DateTimeOffset createdAt)
    {
        string time = createdAt.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture);
        return System.IO.Path.Combine(Path, _prefix + time + Extension);
    }

    /// <summary>Lists the backups, the newest first. Without the folder there are none.</summary>
    /// <exception cref="IOException">The folder cannot be read.</exception>
    public IReadOnlyList<StoredBackup> List()
    {
        if (!Directory.Exists(Path))
        {
            return [];
        }

        var backups = new List<StoredBackup>();
        foreach (FileInfo file in new DirectoryInfo(Path).EnumerateFiles(_prefix + "*" + Extension))
        {
            string time = file.Name[_prefix.Length..^Extension.Length];
            if (DateTimeOffset.TryParseExact(
                time,
                TimeFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out DateTimeOffset createdAt))
            {
                backups.Add(new StoredBackup(file.FullName, createdAt, file.Length));
            }
        }

        backups.Sort((first, second) => second.CreatedAt.CompareTo(first.CreatedAt));
        return backups;
    }

    /// <summary>Deletes what is too old, and what an interrupted backup has left behind.</summary>
    /// <returns>The backups that are still there, the newest first.</returns>
    /// <exception cref="IOException">A file cannot be deleted.</exception>
    public IReadOnlyList<StoredBackup> CleanUp(BackupRetention retention, DateTimeOffset now)
    {
        foreach (StoredBackup backup in retention.FindExpired(List(), now))
        {
            File.Delete(backup.Path);
        }

        foreach (string unfinished in Directory.EnumerateFiles(
            Path,
            _prefix + "*" + Extension + UnfinishedExtension))
        {
            File.Delete(unfinished);
        }

        return List();
    }
}
