namespace Tavrn.Hosting.Updates;

/// <summary>A file in a package.</summary>
/// <param name="Path">Where it belongs, with "/" between folders.</param>
/// <param name="SizeBytes">The size of the file.</param>
/// <param name="Sha256">Its checksum in hexadecimal.</param>
public sealed record ReleasedFile(string Path, long SizeBytes, string Sha256);
