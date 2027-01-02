namespace Tavrn.Protocol;

/// <summary>What apps and Nodes must agree on to send files. The addresses are described in file.proto.</summary>
public static class FileRules
{
    /// <summary>How many files one message can have.</summary>
    public const int MostPerMessage = 9;

    /// <summary>The longest name of a file, with its ending.</summary>
    public const int LongestName = 200;

    /// <summary>
    /// Says at which byte the sent content begins, or how much of it the Node has. Named as in the coming internet
    /// standard for uploads that can be continued.
    /// </summary>
    public const string OffsetHeader = "Upload-Offset";

    /// <summary>
    /// Carries the code of an invitation, so that the icon of a hidden Server can be shown before joining.
    /// </summary>
    public const string InviteHeader = "Tavrn-Invite";

    /// <summary>Where the own profile picture is replaced, removed and loaded.</summary>
    public const string OwnPicturePath = "/files/own/picture";

    /// <summary>Where the content of an upload or of a file is, below the address of the Node.</summary>
    public static string PathOf(ServerId server, ulong file)
    {
        return $"/files/{server}/{file}";
    }

    /// <summary>Where the picture of a sticker, GIF or custom emoji is.</summary>
    /// <param name="server">The Server on which it is used, also if it comes from another one.</param>
    /// <param name="item">Which item.</param>
    public static string PathOfItem(ServerId server, ulong item)
    {
        return $"/files/{server}/items/{item}";
    }

    /// <summary>Where the thumbnail of a channel is.</summary>
    /// <param name="server">The Server of the channel.</param>
    /// <param name="thumbnail">The ID that the channel names.</param>
    public static string PathOfThumbnail(ServerId server, ulong thumbnail)
    {
        return $"/files/{server}/thumbnails/{thumbnail}";
    }

    /// <summary>Where the icon of a Server is.</summary>
    public static string PathOfIcon(ServerId server, ulong icon)
    {
        return $"/files/{server}/icons/{icon}";
    }

    /// <summary>Where the profile picture of a member is.</summary>
    /// <param name="server">A Server that both people have joined.</param>
    /// <param name="picture">The ID that the member names.</param>
    public static string PathOfPicture(ServerId server, ulong picture)
    {
        return $"/files/{server}/pictures/{picture}";
    }
}
