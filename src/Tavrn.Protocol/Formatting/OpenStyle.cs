namespace Tavrn.Protocol.Formatting;

/// <summary>A style whose closing mark was not found yet, with everything that came since.</summary>
/// <param name="Mark">What has opened it. It becomes normal text if the closing mark is missing.</param>
/// <param name="Style">How the parts look.</param>
internal sealed record OpenStyle(string Mark, TextStyle Style)
{
    public List<TextPart> Parts { get; } = [];
}
