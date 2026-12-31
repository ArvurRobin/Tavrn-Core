namespace Tavrn.Client;

/// <summary>Everything the Node needs for a login. See <see cref="NodeLogin"/>.</summary>
internal sealed record LoginRequest(string Username, string Password, string Code, string DeviceName, bool IsBrowser);
