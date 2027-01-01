namespace Tavrn.Hosting.Updates;

/// <summary>A published version whose signature was checked.</summary>
/// <param name="Version">Its version.</param>
/// <param name="PublishedAt">When it was signed.</param>
/// <param name="Package">The download for this system.</param>
/// <param name="Manifest">The signed file, byte for byte.</param>
/// <param name="Signature">The signature, to check the files again at every start.</param>
public sealed record Release(
    Version Version,
    DateTimeOffset PublishedAt,
    ReleasePackage Package,
    ReadOnlyMemory<byte> Manifest,
    ReadOnlyMemory<byte> Signature);
