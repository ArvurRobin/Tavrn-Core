namespace Tavrn.Client;

/// <summary>What the Node answered to a login.</summary>
/// <param name="SessionKey">Proves from now on who is logged in. It is a secret. Nothing if the login was
/// refused.</param>
/// <param name="Error">Why it was refused, for example "wrongLogin", or nothing.</param>
/// <param name="WaitSeconds">How long to wait before the next try, or 0.</param>
/// <param name="Reason">What a Node Admin wrote when suspending the account, or nothing.</param>
public sealed record LoginAnswer(string? SessionKey, string? Error = null, int WaitSeconds = 0, string? Reason = null)
{
    /// <summary>Leaves out the session key, so that it cannot be written somewhere by accident.</summary>
    public override string ToString()
    {
        return SessionKey is null ? $"Refused: {Error}" : "Logged in";
    }
}
