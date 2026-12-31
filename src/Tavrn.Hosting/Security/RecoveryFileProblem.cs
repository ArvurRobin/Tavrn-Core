namespace Tavrn.Hosting.Security;

/// <summary>Why a recovery file cannot be opened.</summary>
public enum RecoveryFileProblem
{
    /// <summary>It can be opened.</summary>
    None,

    /// <summary>The file is something else, or damaged so much that it cannot be read.</summary>
    NotARecoveryFile,

    /// <summary>A newer version of Tavrn made the file. This one has to be updated first.</summary>
    MadeByNewerVersion,

    /// <summary>The password is wrong, or someone changed the file. Nobody can tell the two apart.</summary>
    WrongPasswordOrChanged,
}
