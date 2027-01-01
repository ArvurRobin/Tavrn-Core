namespace Tavrn.Hosting.Updates;

/// <summary>Decides where a file from a package may go, so that none can ever be written outside its folder.</summary>
internal static class PackagePath
{
    /// <summary>
    /// Returns the path without the folder that holds the whole package, or nothing if the path is not allowed.
    /// </summary>
    public static string? Read(string archivePath)
    {
        string path = archivePath.StartsWith("./", StringComparison.Ordinal) ? archivePath[2..] : archivePath;
        int end = path.IndexOf('/');
        return end > 0 && IsAllowed(path[(end + 1)..]) ? path[(end + 1)..] : null;
    }

    /// <summary>Only plain names between "/", and nothing that Windows would read differently.</summary>
    public static bool IsAllowed(string path)
    {
        return path.Split('/').All(name => name.Length > 0
            && name.Trim('.').Length > 0
            && !name.AsSpan().ContainsAny('\\', ':', '\0'));
    }
}
