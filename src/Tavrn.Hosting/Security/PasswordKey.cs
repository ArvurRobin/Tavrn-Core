using NSec.Cryptography;

namespace Tavrn.Hosting.Security;

/// <summary>
/// Turns a password into a key for a file that leaves the machine. Argon2id makes trying many passwords slow and
/// expensive.
/// </summary>
internal static class PasswordKey
{
    public const int SaltBytes = 16;

    private const int KeyBytes = 32;

    // 64 MB of memory and 3 rounds, as RFC 9106 recommends for machines with little memory. That is more than for a
    // login, because an attacker who has the file can try passwords for years. These numbers belong to version 1 of
    // every file that uses them: whoever changes them must raise those versions.
    private static readonly PasswordBasedKeyDerivationAlgorithm s_argon2id =
        PasswordBasedKeyDerivationAlgorithm.Argon2id(new Argon2Parameters
        {
            DegreeOfParallelism = 1,
            MemorySize = 64 * 1024,
            NumberOfPasses = 3,
        });

    /// <remarks>Takes about a tenth of a second and 64 MB of memory, on purpose.</remarks>
    /// <param name="password">What the person has chosen.</param>
    /// <param name="salt">Random. Makes the same password lead to another key in every file.</param>
    public static Secret Derive(string password, ReadOnlySpan<byte> salt)
    {
        return new Secret(s_argon2id.DeriveBytes(password, salt, KeyBytes));
    }
}
