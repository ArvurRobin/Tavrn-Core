namespace Tavrn.Protocol.Formatting;

/// <summary>Who is meant by a mention.</summary>
public enum MentionTarget
{
    /// <summary>One person. The ID is that of the account.</summary>
    Person,

    /// <summary>Everyone with a role.</summary>
    Role,

    /// <summary>Everyone in a group.</summary>
    Group,

    /// <summary>Every member. The ID is 0.</summary>
    Everyone,
}
