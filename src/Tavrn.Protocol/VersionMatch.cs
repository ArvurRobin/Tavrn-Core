namespace Tavrn.Protocol;

/// <summary>Whether two programs understand each other, and which of them needs an update if not.</summary>
public enum VersionMatch
{
    /// <summary>They understand each other.</summary>
    Fits,

    /// <summary>The other program is too old.</summary>
    OtherSideOutdated,

    /// <summary>This program is too old.</summary>
    ThisSideOutdated,
}
