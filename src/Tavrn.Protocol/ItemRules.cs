using Tavrn.Protocol.Messages;

namespace Tavrn.Protocol;

/// <summary>
/// What a picture must be like to become a sticker, GIF, custom emoji, thumbnail, icon or profile picture. The same on
/// every Node.
/// </summary>
/// <param name="SmallestPixels">The smallest width and height.</param>
/// <param name="LargestWidth">The largest width in pixels.</param>
/// <param name="LargestHeight">The largest height in pixels.</param>
/// <param name="LargestBytes">The largest size of the file.</param>
public sealed record ItemRules(int SmallestPixels, int LargestWidth, int LargestHeight, long LargestBytes)
{
    /// <summary>The longest name of a sticker or GIF.</summary>
    public const int LongestName = 50;

    private static readonly ItemRules s_sticker = new(128, 512, 512, 512 * 1024);
    private static readonly ItemRules s_emoji = new(32, 128, 128, 256 * 1024);

    // Only the width is limited by decision. The height keeps anyone from filling whole screens.
    private static readonly ItemRules s_gif = new(1, 640, 1280, 5 * 1024 * 1024);

    /// <summary>
    /// The rules for the thumbnails of channels, the icons of Servers and profile pictures. Small, because apps load
    /// them for whole lists.
    /// </summary>
    public static ItemRules SmallPicture { get; } = new(64, 512, 512, 256 * 1024);

    /// <summary>Returns the rules for a kind, or nothing if this program does not know it.</summary>
    public static ItemRules? Find(ItemKind kind)
    {
        return kind switch
        {
            ItemKind.Sticker => s_sticker,
            ItemKind.Gif => s_gif,
            ItemKind.Emoji => s_emoji,
            _ => null,
        };
    }

    /// <summary>Tells whether a picture has the right size in pixels.</summary>
    public bool Fits(int width, int height)
    {
        return width >= SmallestPixels
            && height >= SmallestPixels
            && width <= LargestWidth
            && height <= LargestHeight;
    }
}
