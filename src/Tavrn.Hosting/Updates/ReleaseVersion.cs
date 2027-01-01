using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Tavrn.Hosting.Updates;

/// <summary>Versions are three numbers, such as "1.4.0". Nothing else is allowed, so it can name a folder.</summary>
public static class ReleaseVersion
{
    /// <summary>Returns the version of a program that is running.</summary>
    public static Version Of(Assembly program)
    {
        Version version = program.GetName().Version ?? new Version(0, 0, 0);
        return new Version(version.Major, version.Minor, version.Build);
    }

    /// <summary>Reads a version, and refuses every other way of writing it.</summary>
    public static bool TryParse(string text, [NotNullWhen(true)] out Version? version)
    {
        return Version.TryParse(text, out version)
            && version is { Build: >= 0, Revision: < 0 }
            && version.ToString() == text;
    }
}
