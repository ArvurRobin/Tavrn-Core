using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Tavrn.Hosting.Security;

namespace Tavrn.Hosting.Updates;

/// <summary>Describes and signs a release. Used by the release tool, never by a running program.</summary>
public static class ReleaseBuilder
{
    /// <summary>What the name of every package ends with.</summary>
    public const string PackageExtension = ".tar.gz";

    /// <summary>Describes all packages of a version in a folder.</summary>
    /// <param name="folder">Holds files like "tavrn-node-1.4.0-linux-x64.tar.gz".</param>
    /// <param name="program">For example "tavrn-node".</param>
    /// <param name="version">For example "1.4.0".</param>
    /// <param name="time">The clock, which tests replace.</param>
    /// <exception cref="InvalidDataException">A package cannot be used.</exception>
    public static ReleaseManifest Describe(string folder, string program, string version, TimeProvider time)
    {
        string prefix = $"{program}-{version}-";
        ReleasePackage[] packages =
        [
            .. Directory.EnumerateFiles(folder, prefix + "*" + PackageExtension)
                .Order(StringComparer.Ordinal)
                .Select(path => DescribePackage(path, Path.GetFileName(path)[prefix.Length..^PackageExtension.Length])),
        ];
        return new ReleaseManifest(ReleaseManifest.CurrentFormat, program, version, time.GetUtcNow(), packages);
    }

    /// <summary>Writes release.json and its signature into the folder of the packages.</summary>
    public static void Sign(string folder, ReleaseManifest manifest, SigningKey key)
    {
        byte[] content = JsonSerializer.SerializeToUtf8Bytes(manifest, UpdateFormat.Default.ReleaseManifest);
        File.WriteAllBytes(Path.Combine(folder, ReleaseSource.ManifestName), content);
        File.WriteAllBytes(Path.Combine(folder, ReleaseSource.SignatureName), key.Sign(content));
    }

    private static ReleasePackage DescribePackage(string path, string system)
    {
        using FileStream package = File.OpenRead(path);
        string sha256 = Convert.ToHexStringLower(SHA256.HashData(package));
        package.Position = 0;

        var files = new List<ReleasedFile>();
        using var unpacked = new GZipStream(package, CompressionMode.Decompress, leaveOpen: true);
        using var archive = new TarReader(unpacked);
        while (archive.GetNextEntry() is TarEntry entry)
        {
            if (entry.EntryType is TarEntryType.Directory)
            {
                continue;
            }

            files.Add(DescribeFile(entry));
        }

        // The program itself is the only file of this kind directly in the package.
        string start = files
            .Select(file => file.Path)
            .Single(file => file.StartsWith("Tavrn.", StringComparison.Ordinal) && IsProgram(file));
        return new ReleasePackage(system, Path.GetFileName(path), package.Length, sha256, start, files);
    }

    private static bool IsProgram(string file)
    {
        return !file.Contains('/') && Path.GetExtension(file) is not (".json" or ".pdb" or ".dbg" or ".dll" or ".so");
    }

    private static ReleasedFile DescribeFile(TarEntry entry)
    {
        string path = PackagePath.Read(entry.Name)
            ?? throw new InvalidDataException($"'{entry.Name}' has no allowed place in a package.");
        if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile))
        {
            throw new InvalidDataException($"'{entry.Name}' is not a normal file.");
        }

        string sha256 = Convert.ToHexStringLower(SHA256.HashData(entry.DataStream ?? Stream.Null));
        return new ReleasedFile(path, entry.Length, sha256);
    }
}
