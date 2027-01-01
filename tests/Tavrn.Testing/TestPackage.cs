using System.Formats.Tar;
using System.IO.Compression;
using System.Text;

namespace Tavrn.Testing;

/// <summary>Makes packages like those of a release.</summary>
public static class TestPackage
{
    /// <summary>Packs files the way the real script does, in one folder.</summary>
    /// <param name="path">The package to write.</param>
    /// <param name="files">The name in the archive and the content of each file.</param>
    public static void Write(string path, params (string Name, string Content)[] files)
    {
        using FileStream file = File.Create(path);
        using var compressed = new GZipStream(file, CompressionLevel.Fastest);
        using var archive = new TarWriter(compressed);
        archive.WriteEntry(new PaxTarEntry(TarEntryType.Directory, "tavrn-node/"));
        foreach ((string name, string content) in files)
        {
            archive.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, name)
            {
                DataStream = new MemoryStream(Encoding.UTF8.GetBytes(content)),
            });
        }
    }
}
