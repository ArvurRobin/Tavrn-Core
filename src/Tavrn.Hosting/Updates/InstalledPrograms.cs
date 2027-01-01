using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Tavrn.Hosting.Updates;

/// <summary>The versions that were downloaded. Each has its own folder, with its signed description in it.</summary>
public sealed class InstalledPrograms
{
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const string FilesName = "files";

    private readonly string _folder;
    private readonly ReleaseTrust _trust;

    /// <param name="folder">Is created with the first version.</param>
    /// <param name="trust">Decides whose releases are accepted.</param>
    public InstalledPrograms(string folder, ReleaseTrust trust)
    {
        _folder = folder;
        _trust = trust;
    }

    /// <summary>Unpacks a downloaded package and checks every file in it. The program does not run yet.</summary>
    /// <exception cref="InvalidDataException">The package is not what the release describes.</exception>
    /// <exception cref="IOException">The files cannot be written, for example because the disk is full.</exception>
    public void Install(Release release, string packageFile)
    {
        string folder = FolderOf(release.Version);
        Remove(folder);
        try
        {
            string files = Path.Combine(folder, FilesName);
            CreateFolder(files);
            Unpack(packageFile, files, release.Package);
            File.WriteAllBytes(Path.Combine(folder, ReleaseSource.ManifestName), release.Manifest.Span);
            File.WriteAllBytes(Path.Combine(folder, ReleaseSource.SignatureName), release.Signature.Span);
            if (FindStart(release.Version) is null)
            {
                throw new InvalidDataException("The package does not contain what the release describes.");
            }
        }
        catch
        {
            Remove(folder);
            throw;
        }
    }

    /// <summary>
    /// Returns the file that starts a version, or nothing if the version is missing or any of its files has changed.
    /// </summary>
    public string? FindStart(Version version)
    {
        string folder = FolderOf(version);
        string files = Path.Combine(folder, FilesName);
        try
        {
            byte[] manifest = File.ReadAllBytes(Path.Combine(folder, ReleaseSource.ManifestName));
            byte[] signature = File.ReadAllBytes(Path.Combine(folder, ReleaseSource.SignatureName));
            _trust.Check(manifest, signature, out Release? release);
            return release?.Version == version && IsUnchanged(files, release.Package)
                ? Path.Combine(files, release.Package.Start)
                : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Deletes all versions except one, and what an interrupted installation has left behind.</summary>
    /// <param name="keep">Stays. Nothing if none is needed.</param>
    public void RemoveOthers(Version? keep)
    {
        if (!Directory.Exists(_folder))
        {
            return;
        }

        string? kept = keep is null ? null : FolderOf(keep);
        foreach (string folder in Directory.GetDirectories(_folder).Where(folder => folder != kept))
        {
            Remove(folder);
        }
    }

    private static void Unpack(string packageFile, string folder, ReleasePackage package)
    {
        HashSet<string> expected = [.. package.Files.Select(file => file.Path)];
        using FileStream file = File.OpenRead(packageFile);
        using var unpacked = new GZipStream(file, CompressionMode.Decompress);
        using var archive = new TarReader(unpacked);
        while (archive.GetNextEntry() is TarEntry entry)
        {
            if (entry.EntryType is TarEntryType.Directory)
            {
                continue;
            }

            // Takes each path out, so a second file with the same name is refused as well.
            if (PackagePath.Read(entry.Name) is not string path || !expected.Remove(path))
            {
                throw new InvalidDataException("The package contains a file that the release does not describe.");
            }

            string target = Path.Combine(folder, path);
            CreateFolder(Path.GetDirectoryName(target)!);
            WriteFile(target, entry.DataStream ?? Stream.Null, path == package.Start);
        }
    }

    private static void WriteFile(string path, Stream content, bool isProgram)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = isProgram ? OwnerOnly : OwnerOnly & ~UnixFileMode.UserExecute;
        }

        using var file = new FileStream(path, options);
        content.CopyTo(file);
        file.Flush(flushToDisk: true);
    }

    /// <summary>Tells whether the folder contains exactly the files of the package.</summary>
    private static bool IsUnchanged(string folder, ReleasePackage package)
    {
        int count = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Count();
        return count == package.Files.Count
            && package.Files.All(file => PackagePath.IsAllowed(file.Path) && IsUnchanged(folder, file));
    }

    private static bool IsUnchanged(string folder, ReleasedFile released)
    {
        var file = new FileInfo(Path.Combine(folder, released.Path));
        if (!file.Exists || file.LinkTarget is not null || file.Length != released.SizeBytes)
        {
            return false;
        }

        using FileStream content = file.OpenRead();
        return Convert.ToHexStringLower(SHA256.HashData(content)) == released.Sha256;
    }

    private static void CreateFolder(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path);
        }
        else
        {
            Directory.CreateDirectory(path, OwnerOnly);
        }
    }

    private static void Remove(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private string FolderOf(Version version)
    {
        return Path.Combine(_folder, version.ToString());
    }
}
