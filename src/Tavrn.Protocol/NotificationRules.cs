using Tavrn.Protocol.Messages;

namespace Tavrn.Protocol;

/// <summary>Decides whether a message is worth a notification. The same in every app.</summary>
public static class NotificationRules
{
    /// <summary>Stands for a mute that has no end. The largest whole number that every programming language can hold.
    /// </summary>
    public const long Forever = 9_007_199_254_740_991;

    /// <summary>Tells whether an app should notify its user about a new message of someone else.</summary>
    /// <param name="settings">What the user has chosen on the Server.</param>
    /// <param name="channel">The channel of the message.</param>
    /// <param name="isMentioned">Whether the message mentions the user, by name or together with others.</param>
    /// <param name="now">The time of now, in milliseconds since 1970, UTC.</param>
    public static bool ShouldNotify(
        IReadOnlyCollection<NotificationSetting> settings,
        ulong channel,
        bool isMentioned,
        ulong now)
    {
        NotificationSetting? server = settings.FirstOrDefault(setting => setting.ChannelId == 0);
        NotificationSetting? own = settings.FirstOrDefault(setting => setting.ChannelId == channel);
        if (server?.MutedUntilMs > now || own?.MutedUntilMs > now)
        {
            return false;
        }

        NotificationLevel level = own?.Level is null or NotificationLevel.Unspecified
            ? server?.Level ?? NotificationLevel.Unspecified
            : own.Level;
        return level switch
        {
            NotificationLevel.Nothing => false,
            NotificationLevel.Mentions => isMentioned,
            _ => true,
        };
    }
}
