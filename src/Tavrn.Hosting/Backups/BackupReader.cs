using System.Formats.Tar;
using System.IO.Compression;
using System.Text.Json;
using Tavrn.Hosting.Security;

namespace Tavrn.Hosting.Backups;

/// <summary>Reads a backup from its beginning to its end.</summary>
public sealed class BackupReader : IDisposable
{
    // The real one has about 300 bytes.
    private const int LargestManifestBytes = 64 * 1024;

    private readonly SealedReader _sealedFile;
    private readonly ZstandardStream _compressed;
    private readonly TarReader _archive;

    private BackupReader(SealedReader sealedFile)
    {
        _sealedFile = sealedFile;
        _compressed = new ZstandardStream(sealedFile, CompressionMode.Decompress, leaveOpen: true);
        _archive = new TarReader(_compressed, leaveOpen: true);
        Manifest = ReadManifest();
    }

    /// <summary>What is in the backup.</summary>
    public BackupManifest Manifest { get; }

    /// <summary>Tells whether a password opens the file, because it was made for moving to another machine.</summary>
    /// <param name="source">The file. It must be able to go back.</param>
    public static bool NeedsPassword(Stream source)
    {
        return SealedReader.NeedsPassword(source);
    }

    /// <summary>Opens a backup.</summary>
    /// <param name="source">The file. It stays open, and must be able to go back.</param>
    /// <param name="keys">All keys that may fit. They stay with the caller.</param>
    /// <returns>Nothing if no key fits, or if the file is something else.</returns>
    /// <exception cref="InvalidDataException">The file is damaged, or from a newer version.</exception>
    public static BackupReader? TryOpen(Stream source, IReadOnlyList<Secret> keys)
    {
        return Open(SealedReader.TryOpen(source, keys));
    }

    /// <inheritdoc cref="TryOpen(Stream, IReadOnlyList{Secret})" />
    public static BackupReader? TryOpen(Stream source, string password)
    {
        return Open(SealedReader.TryOpen(source, password));
    }

    /// <summary>Returns the next part, or nothing at the end. Its content can be read until the next call.</summary>
    /// <exception cref="InvalidDataException">The file is damaged, or its end is missing.</exception>
    public (string Name, Stream Content)? ReadNext()
    {
        if (_archive.GetNextEntry() is TarEntry entry)
        {
            return (entry.Name, entry.DataStream ?? Stream.Null);
        }

        // The archive has its own end before the one of the file. Only the latter proves that nothing was cut off.
        _compressed.CopyTo(Stream.Null);
        _sealedFile.CopyTo(Stream.Null);
        return null;
    }

    /// <summary>Writes all parts as files into a folder.</summary>
    /// <param name="folder">Must exist.</param>
    /// <param name="knownNames">
    /// The names that may appear. Others are refused, so that a file can never be written somewhere else.
    /// </param>
    /// <exception cref="InvalidDataException">The file is damaged, or has a part that nobody knows.</exception>
    public void ExtractTo(string folder, IReadOnlyCollection<string> knownNames)
    {
        while (ReadNext() is (string name, Stream content))
        {
            if (!knownNames.Contains(name))
            {
                throw new InvalidDataException("The backup contains something that this version does not know.");
            }

            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            using var file = new FileStream(Path.Combine(folder, name), options);
            content.CopyTo(file);
            file.Flush(flushToDisk: true);
        }
    }

    /// <summary>Closes the archive, but not the file.</summary>
    public void Dispose()
    {
        _archive.Dispose();
        _compressed.Dispose();
        _sealedFile.Dispose();
    }

    private static BackupReader? Open(SealedReader? sealedFile)
    {
        if (sealedFile is null)
        {
            return null;
        }

        try
        {
            return new BackupReader(sealedFile);
        }
        catch
        {
            sealedFile.Dispose();
            throw;
        }
    }

    private BackupManifest ReadManifest()
    {
        TarEntry? entry = _archive.GetNextEntry();
        if (entry is not { Name: BackupFile.ManifestName, DataStream: Stream content, Length: <= LargestManifestBytes })
        {
            throw new InvalidDataException("The backup does not say what it contains.");
        }

        try
        {
            BackupManifest manifest = JsonSerializer.Deserialize(content, BackupFormat.Default.BackupManifest)!;
            return manifest.FormatVersion <= BackupManifest.CurrentFormat
                ? manifest
                : throw new InvalidDataException("The backup was made by a newer version.");
        }
        catch (JsonException)
        {
            throw new InvalidDataException("The backup was made by another version.");
        }
    }
}
