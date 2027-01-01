using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Tavrn.Hosting.Security;

namespace Tavrn.Hosting.Backups;

/// <summary>Writes backups: one file that is a tar archive, compressed with Zstandard, and then encrypted.</summary>
public static class BackupFile
{
    internal const string ManifestName = "manifest.json";

    // On Linux, no other account on the machine may read the file, although it is encrypted.
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    /// <summary>Writes a backup that the stored key opens.</summary>
    /// <param name="path">Where it goes. The file gets this name only once it is complete and was read back.</param>
    /// <param name="manifest">What is in it.</param>
    /// <param name="parts">The content.</param>
    /// <param name="key">Stays with the caller.</param>
    /// <param name="cancellationToken">Gives up and leaves nothing behind.</param>
    /// <exception cref="IOException">The file cannot be written, or reads back differently.</exception>
    public static void Write(
        string path,
        BackupManifest manifest,
        IReadOnlyList<BackupPart> parts,
        Secret key,
        CancellationToken cancellationToken)
    {
        Write(
            path,
            manifest,
            parts,
            target => SealedWriter.ForKey(target, key),
            source => BackupReader.TryOpen(source, [key]),
            cancellationToken);
    }

    /// <summary>Writes a file with the same content that a password opens, for moving to another machine.</summary>
    /// <inheritdoc cref="Write(string, BackupManifest, IReadOnlyList{BackupPart}, Secret, CancellationToken)" />
    public static void Write(
        string path,
        BackupManifest manifest,
        IReadOnlyList<BackupPart> parts,
        string password,
        CancellationToken cancellationToken)
    {
        Write(
            path,
            manifest,
            parts,
            target => SealedWriter.ForPassword(target, password),
            source => BackupReader.TryOpen(source, password),
            cancellationToken);
    }

    private static void Write(
        string path,
        BackupManifest manifest,
        IReadOnlyList<BackupPart> parts,
        Func<Stream, SealedWriter> seal,
        Func<Stream, BackupReader?> open,
        CancellationToken cancellationToken)
    {
        string unfinishedPath = path + BackupFolder.UnfinishedExtension;
        try
        {
            using (FileStream file = Create(unfinishedPath))
            {
                using SealedWriter sealedFile = seal(file);
                WriteArchive(sealedFile, manifest, parts, cancellationToken);
                sealedFile.Finish();
                file.Flush(flushToDisk: true);
            }

            Check(unfinishedPath, parts, open, cancellationToken);
            File.Move(unfinishedPath, path, overwrite: true);
        }
        catch
        {
            File.Delete(unfinishedPath);
            throw;
        }
    }

    private static FileStream Create(string path)
    {
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = OwnerOnly;
        }

        return new FileStream(path, options);
    }

    private static void WriteArchive(
        Stream target,
        BackupManifest manifest,
        IReadOnlyList<BackupPart> parts,
        CancellationToken cancellationToken)
    {
        using var compressed = new ZstandardStream(target, CompressionLevel.Fastest, leaveOpen: true);
        using var archive = new TarWriter(compressed, TarEntryFormat.Pax, leaveOpen: true);
        byte[] manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest, BackupFormat.Default.BackupManifest);
        BackupPart[] all = [BackupPart.FromBytes(ManifestName, manifestBytes), .. parts];
        foreach (BackupPart part in all)
        {
            using Stream content = new CancellableStream(part.Open(), cancellationToken);
            archive.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, part.Name) { DataStream = content });
        }
    }

    /// <summary>Reads the whole file back and compares it, so that the backup is known to work.</summary>
    private static void Check(
        string path,
        IReadOnlyList<BackupPart> parts,
        Func<Stream, BackupReader?> open,
        CancellationToken cancellationToken)
    {
        using FileStream file = File.OpenRead(path);
        using BackupReader reader = open(file) ?? throw new InvalidDataException("The new backup cannot be opened.");
        foreach (BackupPart part in parts)
        {
            (string name, Stream content) = reader.ReadNext()
                ?? throw new InvalidDataException("The new backup is incomplete.");
            using Stream original = new CancellableStream(part.Open(), cancellationToken);
            if (name != part.Name || !SHA256.HashData(content).SequenceEqual(SHA256.HashData(original)))
            {
                throw new InvalidDataException("The new backup does not contain what was written into it.");
            }
        }

        // Also reads the end, which shows that nothing is missing.
        if (reader.ReadNext() is not null)
        {
            throw new InvalidDataException("The new backup contains too much.");
        }
    }
}
