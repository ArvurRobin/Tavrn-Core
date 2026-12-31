using OtpNet;

namespace Tavrn.Hosting.Security;

/// <summary>
/// What an authenticator app and the program both know. From it and the time, both calculate the same six digits,
/// which change every 30 seconds (TOTP, RFC 6238).
/// </summary>
public sealed class AuthenticatorSecret : IDisposable
{
    // 160 bits, as RFC 4226 recommends.
    private const int LengthBytes = 20;

    // The code before and after the current one also count, because clocks differ and typing takes time.
    private static readonly VerificationWindow s_window = new(previous: 1, future: 1);

    private readonly Secret _secret;

    /// <param name="secret">Belongs to this object from now on, and is wiped with it.</param>
    public AuthenticatorSecret(Secret secret)
    {
        _secret = secret;
    }

    /// <summary>The secret as it is stored. It must be encrypted there.</summary>
    public ReadOnlySpan<byte> Bytes => _secret.Bytes;

    /// <summary>Creates a new random secret.</summary>
    public static AuthenticatorSecret Create()
    {
        return new AuthenticatorSecret(Secret.CreateRandom(LengthBytes));
    }

    /// <summary>Returns the secret as text, for people who type it into their app. Only for its owner.</summary>
    public string Reveal()
    {
        return Base32Encoding.ToString(_secret.Bytes.ToArray());
    }

    /// <summary>
    /// Returns the address that authenticator apps read from a QR code. It contains the secret, so it is only for
    /// its owner.
    /// </summary>
    /// <param name="issuer">What the account belongs to, for example the name of the Node.</param>
    /// <param name="accountName">The username.</param>
    public string RevealAsAddress(string issuer, string accountName)
    {
        string safeIssuer = Uri.EscapeDataString(issuer);
        return $"otpauth://totp/{safeIssuer}:{Uri.EscapeDataString(accountName)}?secret={Reveal()}&issuer={safeIssuer}";
    }

    /// <summary>Checks a code from the app.</summary>
    /// <param name="code">What the person entered. Spaces are fine, because many apps show one in the middle.</param>
    /// <param name="now">The current time.</param>
    /// <param name="lastUsedStep">The step of the last accepted code, or 0 if there was none.</param>
    /// <param name="usedStep">
    /// The step of this code. Storing it stops someone who has watched the person from using the same code again.
    /// </param>
    public bool TryUse(string code, DateTimeOffset now, long lastUsedStep, out long usedStep)
    {
        var calculator = new Totp(_secret.Bytes.ToArray());
        string digits = code.Replace(" ", "", StringComparison.Ordinal);
        return calculator.VerifyTotp(now.UtcDateTime, digits, out usedStep, s_window) && usedStep > lastUsedStep;
    }

    /// <summary>Always "hidden", so that the secret cannot be written somewhere by accident.</summary>
    public override string ToString()
    {
        return "hidden";
    }

    /// <summary>Wipes the secret from memory.</summary>
    public void Dispose()
    {
        _secret.Dispose();
    }
}
