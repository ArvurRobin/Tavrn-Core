namespace Tavrn.Protocol;

/// <summary>
/// The levels of each permission that are above the lowest one, 0. Each level includes the ones before it. The numbers
/// are stored by every Node, so they never change.
/// </summary>
public static class PermissionLevels
{
    /// <summary>Read messages.</summary>
    public const int MessagesRead = 1;

    /// <summary>Also send them.</summary>
    public const int MessagesSend = 2;

    /// <summary>Open and download files.</summary>
    public const int FilesDownload = 1;

    /// <summary>Also send them.</summary>
    public const int FilesSend = 2;

    /// <summary>Use reactions, stickers, GIFs and custom emojis.</summary>
    public const int ExpressionsUse = 1;

    /// <summary>Answer posts in forums and vote in polls.</summary>
    public const int ThreadsAndPollsTakePart = 1;

    /// <summary>Also create them.</summary>
    public const int ThreadsAndPollsCreate = 2;

    /// <summary>Mention single people.</summary>
    public const int MentionsPeople = 1;

    /// <summary>Also mention roles, groups and everyone.</summary>
    public const int MentionsEveryone = 2;

    /// <summary>Pin messages of others, and posts in forums.</summary>
    public const int ModerateMessagesPin = 1;

    /// <summary>Also delete them, and close posts in forums.</summary>
    public const int ModerateMessagesDelete = 2;

    /// <summary>Join a voice channel and listen.</summary>
    public const int VoiceListen = 1;

    /// <summary>Also speak.</summary>
    public const int VoiceSpeak = 2;

    /// <summary>Mute others for everyone.</summary>
    public const int ModerateVoiceMute = 1;

    /// <summary>Also move others to another channel and disconnect them.</summary>
    public const int ModerateVoiceMove = 2;

    /// <summary>Add stickers, GIFs and emojis. Everyone can look at them, even on the lowest level.</summary>
    public const int RepositoriesAdd = 1;

    /// <summary>Also change and remove what others have added.</summary>
    public const int RepositoriesManage = 2;

    /// <summary>Create invitations.</summary>
    public const int AddingMembersInvite = 1;

    /// <summary>Also decide about applications.</summary>
    public const int AddingMembersApprove = 2;

    /// <summary>Let members only read and listen for a while.</summary>
    public const int ModerateMembersTimeOut = 1;

    /// <summary>Also remove them from the Server.</summary>
    public const int ModerateMembersRemove = 2;

    /// <summary>Also keep them from coming back.</summary>
    public const int ModerateMembersBan = 3;

    /// <summary>Change channels and categories.</summary>
    public const int ChannelsEdit = 1;

    /// <summary>Also create and delete them.</summary>
    public const int ChannelsCreate = 2;

    /// <summary>Give roles to members and add them to groups.</summary>
    public const int RolesAndGroupsAssign = 1;

    /// <summary>Also create, change and delete roles and groups, and set permissions for a channel.</summary>
    public const int RolesAndGroupsChange = 2;

    /// <summary>Change the settings of bots.</summary>
    public const int BotsConfigure = 1;

    /// <summary>Also add and remove them.</summary>
    public const int BotsAdd = 2;

    /// <summary>See the settings of the Server.</summary>
    public const int ServerSettingsView = 1;

    /// <summary>Also change them.</summary>
    public const int ServerSettingsChange = 2;

    /// <summary>Read the log of admin and moderation actions.</summary>
    public const int ActionLogView = 1;
}
