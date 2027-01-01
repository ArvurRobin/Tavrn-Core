namespace Tavrn.Hosting.Updates;

/// <summary>The download for one system.</summary>
/// <param name="System">For example "linux-x64".</param>
/// <param name="File">The name of the download, which lies next to release.json.</param>
/// <param name="SizeBytes">The size of the download.</param>
/// <param name="Sha256">The checksum of the download in hexadecimal.</param>
/// <param name="Start">The file in the package that starts the program.</param>
/// <param name="Files">Everything in the package.</param>
public sealed record ReleasePackage(
    string System,
    string File,
    long SizeBytes,
    string Sha256,
    string Start,
    IReadOnlyList<ReleasedFile> Files);
