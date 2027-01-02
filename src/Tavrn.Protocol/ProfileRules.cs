namespace Tavrn.Protocol;

/// <summary>How long the texts are that describe people and Servers. The same on every Node.</summary>
public static class ProfileRules
{
    /// <summary>What people write about themselves, counted in UTF-16 code units.</summary>
    public const int LongestAbout = 500;

    /// <summary>What a Server says about itself.</summary>
    public const int LongestDescription = 300;
}
