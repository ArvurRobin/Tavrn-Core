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
}
