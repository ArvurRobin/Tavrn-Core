namespace Tavrn.Hosting.Updates;

/// <summary>Why a release cannot be used.</summary>
public enum ReleaseProblem
{
    /// <summary>There is no problem.</summary>
    None = 0,

    /// <summary>The address gives no answer, or not the expected file.</summary>
    Unreachable,

    /// <summary>It was not signed with a key that this program trusts, or was changed afterwards.</summary>
    WrongSignature,

    /// <summary>It is for another program, or arranged in a way that this version does not know.</summary>
    NotUnderstood,

    /// <summary>There is no package for this system.</summary>
    NotForThisSystem,

    /// <summary>The download is not what the release describes.</summary>
    DamagedDownload,
}
