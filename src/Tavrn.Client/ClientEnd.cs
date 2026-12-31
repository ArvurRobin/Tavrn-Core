namespace Tavrn.Client;

/// <summary>Why connecting again would not help.</summary>
public enum ClientEnd
{
    /// <summary>The device was logged out, or the account was suspended or deleted. A new login is needed.</summary>
    SessionEnded,

    /// <summary>This app is too old for the Node.</summary>
    AppOutdated,

    /// <summary>The Node is too old for this app. Its Node Admin has to update it.</summary>
    NodeOutdated,

    /// <summary>Someone with another key answers at the address of the Node.</summary>
    WrongKey,
}
