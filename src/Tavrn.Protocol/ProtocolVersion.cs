namespace Tavrn.Protocol;

/// <summary>
/// Decides whether two programs understand each other. The version only rises when older programs would misunderstand
/// something. New kinds of messages do not need it, because older programs skip them.
/// </summary>
public static class ProtocolVersion
{
    /// <summary>The version that this program speaks.</summary>
    public const uint Current = 1;

    /// <summary>The oldest version that this program still understands.</summary>
    public const uint OldestSupported = 1;

    /// <summary>Compares this program with the one on the other side.</summary>
    /// <param name="version">The version the other program speaks.</param>
    /// <param name="oldestSupported">The oldest version the other program still understands.</param>
    public static VersionMatch Compare(uint version, uint oldestSupported)
    {
        if (version < OldestSupported)
        {
            return VersionMatch.OtherSideOutdated;
        }

        return oldestSupported > Current ? VersionMatch.ThisSideOutdated : VersionMatch.Fits;
    }
}
