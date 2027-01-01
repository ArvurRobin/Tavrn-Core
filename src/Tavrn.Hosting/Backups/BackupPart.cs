namespace Tavrn.Hosting.Backups;

/// <summary>Something that a backup contains besides its manifest.</summary>
/// <param name="Name">A plain file name, for example "tavrn.db".</param>
/// <param name="Open">Opens the content from its beginning. Called twice, for writing and for checking.</param>
public sealed record BackupPart(string Name, Func<Stream> Open)
{
    /// <summary>A file on the disk.</summary>
    public static BackupPart FromFile(string name, string path)
    {
        return new BackupPart(name, () => File.OpenRead(path));
    }

    /// <summary>A few bytes, such as a key.</summary>
    /// <param name="name">A plain file name.</param>
    /// <param name="content">The caller wipes it, if it is secret.</param>
    public static BackupPart FromBytes(string name, byte[] content)
    {
        return new BackupPart(name, () => new MemoryStream(content, writable: false));
    }
}
