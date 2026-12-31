namespace Tavrn.Protocol;

/// <summary>What arrived on a live connection.</summary>
/// <param name="Outcome">Whether it is a message.</param>
/// <param name="Message">The message, or nothing for every other outcome.</param>
public readonly record struct ReceiveResult<T>(ReceiveOutcome Outcome, T? Message = null)
    where T : class;
