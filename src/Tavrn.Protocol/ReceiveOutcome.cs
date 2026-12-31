namespace Tavrn.Protocol;

/// <summary>What became of waiting for the next message.</summary>
public enum ReceiveOutcome
{
    /// <summary>A message has arrived.</summary>
    Received,

    /// <summary>The other side has ended the connection.</summary>
    Closed,

    /// <summary>The other side sent something that is not a message.</summary>
    Invalid,

    /// <summary>The message is larger than allowed. The rest of it was not read.</summary>
    TooLarge,
}
