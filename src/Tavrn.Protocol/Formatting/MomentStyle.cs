namespace Tavrn.Protocol.Formatting;

/// <summary>How a moment is written. Each app does that in the language of its user.</summary>
public enum MomentStyle
{
    /// <summary>Written as "t", for example 16:20.</summary>
    ShortTime,

    /// <summary>Written as "T", for example 16:20:30.</summary>
    LongTime,

    /// <summary>Written as "d", for example 20.04.2027.</summary>
    ShortDate,

    /// <summary>Written as "D", for example 20 April 2027.</summary>
    LongDate,

    /// <summary>Written as "f" or left out, for example 20 April 2027 16:20.</summary>
    DateAndTime,

    /// <summary>Written as "F", for example Tuesday, 20 April 2027 16:20.</summary>
    LongDateAndTime,

    /// <summary>Written as "R", for example "in two months".</summary>
    Relative,
}
