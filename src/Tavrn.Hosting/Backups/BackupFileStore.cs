using System.Globalization;
using System.Security.Cryptography;
using Tavrn.Hosting.Security;

namespace Tavrn.Hosting.Backups;

/// <summary>
/// The uploaded files that belong to the backups in a folder. They lie beside the backups, each one encrypted and only
/// once, so a new backup only has to add the new files.
/// </summary>
/// <remarks>
/// A file that the newest backup does not need any more is marked with another name, and its time says since when. It is
/// deleted once every backup is newer than that. So nothing has to remember which backup needs which file.
/// </remarks>
public sealed class BackupFileStore
{
    private const string FolderSuffix = "-files";
    private const string DroppedExtension = ".dropped";

    // Enough that two files never get the same name.
    private const int NameBytes = 16;

    private readonly string _path;
    private readonly IReadOnlyList<Secret> _keys;

    // Names without an ending.
    private readonly HashSet<UInt128> _present = [];
    private readonly HashSet<UInt128> _dropped = [];

    // Which of the files the backup that is being made needs.
    private readonly HashSet<UInt128> _needed = [];

    /// <param name="folder">The folder with the backups.</param>
    /// <param name="program">The same as for <see cref="BackupFolder"/>.</param>
    /// <param name="keys">New files get the first one. The others may open older ones. They stay with the caller.</param>
    /// <exception cref="IOException">The folder cannot be read.</exception>
    public BackupFileStore(string folder, string program, IReadOnlyList<Secret> keys)
    {
        _path = Path.Combine(folder, program + FolderSuffix);
        _keys = keys;
        if (Directory.Exists(_path))
        {
            ReadNames();
        }
    }

    /// <summary>Tells whether the file is there, and remembers that the new backup needs it.</summary>
    /// <param name="hash">The SHA-256 of the content.</param>
    public bool Keep(ReadOnlySpan<byte> hash)
    {
        UInt128 name = NameOf(hash, _keys[0]);
        if (_dropped.Remove(name))
        {
            // Someone has uploaded the same content again.
            File.Move(PathOf(name) + DroppedExtension, PathOf(name), overwrite: true);
            _present.Add(name);
        }

        bool isPresent = _present.Contains(name);
        if (isPresent)
        {
            _needed.Add(name);
        }

        return isPresent;
    }

    /// <summary>Adds a file, and reads it back.</summary>
    /// <param name="hash">The SHA-256 of the content.</param>
    /// <param name="path">Where the content is.</param>
    /// <param name="pace">How fast to work.</param>
    /// <returns>False if the content is not what it should be, or no longer there.</returns>
    /// <exception cref="IOException">The file cannot be written.</exception>
    public bool TryAdd(ReadOnlySpan<byte> hash, string path, Pace pace)
    {
        using FileStream? original = TryOpen(path);
        if (original is null)
        {
            return false;
        }

        UInt128 name = NameOf(hash, _keys[0]);
        string target = PathOf(name);
        string unfinished = target + BackupFolder.UnfinishedExtension;
        CreateFolder(Path.GetDirectoryName(target)!);
        try
        {
            using (FileStream file = BackupFile.Create(unfinished))
            {
                using Stream content = new PacedStream(original, pace);
                using SealedWriter sealedFile = SealedWriter.ForKey(file, _keys[0]);
                content.CopyTo(sealedFile);
                sealedFile.Finish();
                file.Flush(flushToDisk: true);
            }

            if (!HasContent(unfinished, hash, pace))
            {
                return false;
            }

            File.Move(unfinished, target, overwrite: true);
            _present.Add(name);
            _needed.Add(name);
            return true;
        }
        finally
        {
            File.Delete(unfinished);
        }
    }

    /// <summary>Marks the files that the new backup does not need, and deletes those that no backup needs.</summary>
    /// <param name="now">The time of the new backup.</param>
    /// <param name="oldest">The time of the oldest backup that is left.</param>
    /// <exception cref="IOException">A file cannot be renamed or deleted.</exception>
    public void CleanUp(DateTimeOffset now, DateTimeOffset oldest)
    {
        foreach (UInt128 name in _present.Except(_needed))
        {
            string path = PathOf(name);
            File.SetLastWriteTimeUtc(path, now.UtcDateTime);
            File.Move(path, path + DroppedExtension, overwrite: true);
            _dropped.Add(name);
        }

        _present.IntersectWith(_needed);
        foreach (UInt128 name in _dropped)
        {
            string path = PathOf(name) + DroppedExtension;
            if (File.GetLastWriteTimeUtc(path) < oldest.UtcDateTime)
            {
                File.Delete(path);
            }
        }
    }

    /// <summary>Writes a file back to where it was.</summary>
    /// <param name="hash">The SHA-256 of the content.</param>
    /// <param name="target">The new file. Its folder must exist.</param>
    /// <param name="pace">How fast to work.</param>
    /// <returns>False if the file is missing or damaged. Nothing is left behind then.</returns>
    /// <exception cref="IOException">The file cannot be written.</exception>
    public bool TryRestore(ReadOnlySpan<byte> hash, string target, Pace pace)
    {
        foreach (Secret key in _keys)
        {
            string path = PathOf(NameOf(hash, key));
            path = File.Exists(path) ? path : path + DroppedExtension;
            if (!File.Exists(path) || !HasContent(path, hash, pace))
            {
                continue;
            }

            using FileStream source = File.OpenRead(path);
            using SealedReader content = SealedReader.TryOpen(source, _keys)!;
            BackupFile.WriteSafely(target, content);
            return true;
        }

        return false;
    }

    private static FileStream? TryOpen(string path)
    {
        try
        {
            // The program may delete the file at any time, because someone has deleted the last message with it.
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private bool HasContent(string path, ReadOnlySpan<byte> hash, Pace pace)
    {
        using FileStream source = File.OpenRead(path);
        using SealedReader? opened = SealedReader.TryOpen(source, _keys);
        if (opened is null)
        {
            return false;
        }

        using Stream content = new PacedStream(opened, pace);
        try
        {
            return SHA256.HashData(content).AsSpan().SequenceEqual(hash);
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>
    /// Makes the name of a file. It depends on the key, because the hash itself would tell everyone who can see the
    /// folder whether the Node has a certain file.
    /// </summary>
    private static UInt128 NameOf(ReadOnlySpan<byte> hash, Secret key)
    {
        Span<byte> name = stackalloc byte[HMACSHA256.HashSizeInBytes];
        HMACSHA256.HashData(key.Bytes, hash, name);
        return UInt128.Parse(
            Convert.ToHexStringLower(name[..NameBytes]),
            NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture);
    }

    private string PathOf(UInt128 name)
    {
        // Folders with many thousands of files are slow on some systems.
        string text = name.ToString("x32", CultureInfo.InvariantCulture);
        return Path.Combine(_path, text[..2], text);
    }

    private static void CreateFolder(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path);
        }
        else
        {
            Directory.CreateDirectory(
                path,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private void ReadNames()
    {
        foreach (string path in Directory.EnumerateFiles(_path, "*", SearchOption.AllDirectories))
        {
            ReadOnlySpan<char> file = Path.GetFileName(path.AsSpan());
            bool isDropped = file.EndsWith(DroppedExtension, StringComparison.Ordinal);
            ReadOnlySpan<char> name = isDropped ? file[..^DroppedExtension.Length] : file;
            if (name.Length == 2 * NameBytes
                && UInt128.TryParse(
                    name,
                    NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture,
                    out UInt128 number))
            {
                (isDropped ? _dropped : _present).Add(number);
            }
            else if (file.EndsWith(BackupFolder.UnfinishedExtension, StringComparison.Ordinal))
            {
                // A power cut has interrupted a backup.
                File.Delete(path);
            }
        }
    }
}
