namespace Tavrn.Hosting.Storage;

/// <summary>
/// Writes small files that a program cannot do without, such as its settings and keys. A power cut leaves either
/// the complete file or none, never half of one.
/// </summary>
public static class DurableFile
{
    // On Linux, no other account on the machine may read the file.
    // On Windows, it takes over the access rights of its folder.
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    /// <summary>Writes a file that does not exist yet.</summary>
    /// <exception cref="IOException">The file already exists, or it cannot be written.</exception>
    public static void Create(string path, ReadOnlySpan<byte> content)
    {
        Write(path, content, overwrite: false);
    }

    /// <summary>Writes a file, and replaces the one that may already be there.</summary>
    /// <exception cref="IOException">The file cannot be written.</exception>
    public static void Replace(string path, ReadOnlySpan<byte> content)
    {
        Write(path, content, overwrite: true);
    }

    private static void Write(string path, ReadOnlySpan<byte> content, bool overwrite)
    {
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = OwnerOnly;
        }

        // The file gets its real name only once its content is safely on disk.
        string unfinishedPath = path + ".new";
        using (var file = new FileStream(unfinishedPath, options))
        {
            file.Write(content);
            file.Flush(flushToDisk: true);
        }

        File.Move(unfinishedPath, path, overwrite);
    }
}
