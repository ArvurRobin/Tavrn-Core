namespace Tavrn.Hosting.Updates;

/// <summary>The content of release.json, which describes a published version. It is signed.</summary>
/// <param name="FormatVersion">How this file is arranged.</param>
/// <param name="Program">Which program it is, for example "tavrn-node".</param>
/// <param name="Version">Three numbers, for example "1.4.0".</param>
/// <param name="PublishedAt">When it was signed.</param>
/// <param name="Packages">One for each system.</param>
public sealed record ReleaseManifest(
    int FormatVersion,
    string Program,
    string Version,
    DateTimeOffset PublishedAt,
    IReadOnlyList<ReleasePackage> Packages)
{
    /// <summary>The format that this version writes, and the newest that it reads.</summary>
    public const int CurrentFormat = 1;
}
