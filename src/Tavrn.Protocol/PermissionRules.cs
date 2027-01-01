using Tavrn.Protocol.Messages;

namespace Tavrn.Protocol;

/// <summary>What is fixed about each permission, so that apps and Nodes agree on it.</summary>
public static class PermissionRules
{
    /// <summary>One more than the number of the last permission, which is the length of a list of all levels.</summary>
    public const int Count = (int)Permission.ActionLog + 1;

    /// <summary>The same for the permissions that can be set for a single channel. They come first.</summary>
    public const int ChannelCount = (int)Permission.ModerateVoice + 1;

    // In the order of the permissions. The first entry stands for "unspecified".
    private static ReadOnlySpan<byte> HighestLevels => [0, 2, 2, 1, 2, 2, 2, 2, 2, 2, 2, 3, 2, 2, 2, 2, 1];

    private static ReadOnlySpan<byte> UserLevels => [0, 2, 2, 1, 2, 1, 0, 2, 0, 1, 0, 0, 0, 0, 0, 0, 0];

    // Someone in a time-out can still read, download and listen.
    private static ReadOnlySpan<byte> TimeOutLevels => [0, 1, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    /// <summary>Tells whether this program knows the permission. Newer apps may know more.</summary>
    public static bool IsKnown(Permission permission)
    {
        return permission is > Permission.Unspecified and < (Permission)Count;
    }

    /// <summary>Tells whether a channel can have its own level. The others always apply to the whole Server.</summary>
    public static bool CanBeSetPerChannel(Permission permission)
    {
        return permission is > Permission.Unspecified and < (Permission)ChannelCount;
    }

    /// <summary>The level that Admins always have.</summary>
    public static int GetHighestLevel(Permission permission)
    {
        return HighestLevels[(int)permission];
    }

    /// <summary>The level of the built-in User role on a new Server.</summary>
    public static int GetUserLevel(Permission permission)
    {
        return UserLevels[(int)permission];
    }

    /// <summary>The level that stays at most during a time-out.</summary>
    public static int GetTimeOutLevel(Permission permission)
    {
        return TimeOutLevels[(int)permission];
    }
}
