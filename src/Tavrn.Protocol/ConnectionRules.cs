namespace Tavrn.Protocol;

/// <summary>What apps and Nodes must agree on before they can exchange the first message.</summary>
public static class ConnectionRules
{
    /// <summary>Where a Node accepts the live connection.</summary>
    public const string Path = "/connect";

    /// <summary>The largest message that a Node accepts from an app.</summary>
    public const int LargestAppMessageBytes = 64 * 1024;

    /// <summary>
    /// The largest message that an app accepts from a Node. Answers can hold a page of history, so it is larger.
    /// </summary>
    public const int LargestNodeMessageBytes = 1024 * 1024;

    /// <summary>
    /// The name apps ask for when they start an encrypted connection. The Node then proves itself with its own key
    /// instead of the certificate for browsers. The ending ".invalid" is reserved, so no real website can have it.
    /// </summary>
    public const string AppTlsName = "tavrn-node.invalid";
}
