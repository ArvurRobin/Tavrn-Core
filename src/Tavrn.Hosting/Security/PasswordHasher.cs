using System.Security.Cryptography;
using NSec.Cryptography;

namespace Tavrn.Hosting.Security;

/// <summary>
/// Turns login passwords into something that can be stored safely, and checks them. The password itself is never
/// stored.
/// </summary>
/// <remarks>
/// Argon2id makes each try slow and memory-hungry on purpose, also for an attacker who has stolen the database. So
/// that many logins at once cannot fill the memory, they are worked on one after the other. Each takes only a moment.
/// </remarks>
public sealed class PasswordHasher : IDisposable
{
    private const int MostAtOnce = 1;
    private const byte CurrentVersion = 1;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;
    private const int StoredBytes = 1 + SaltBytes + HashBytes;

    // 19 MB of memory and 2 rounds, as OWASP recommends. These numbers belong to version 1: whoever changes them must
    // add a version, so that existing passwords still work.
    private static readonly PasswordBasedKeyDerivationAlgorithm s_argon2id =
        PasswordBasedKeyDerivationAlgorithm.Argon2id(new Argon2Parameters
        {
            DegreeOfParallelism = 1,
            MemorySize = 19 * 1024,
            NumberOfPasses = 2,
        });

    private readonly SemaphoreSlim _places = new(MostAtOnce);

    /// <summary>Returns what to store for a new password: version, random salt and hash.</summary>
    public async Task<byte[]> HashAsync(string password, CancellationToken cancellationToken)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
        byte[] hash = await DeriveAsync(password, salt, cancellationToken);
        return [CurrentVersion, .. salt, .. hash];
    }

    /// <summary>Tells whether the password is the one that was stored.</summary>
    /// <param name="password">What the person entered.</param>
    /// <param name="stored">
    /// What <see cref="HashAsync"/> returned for the right password, or nothing if there is no such account. The answer
    /// is false then, but takes as long as for a real one, so the time does not reveal which accounts exist.
    /// </param>
    /// <param name="cancellationToken">Ends the wait for a free place.</param>
    /// <exception cref="ArgumentException">The stored value does not come from this class.</exception>
    public async Task<bool> MatchesAsync(string password, byte[]? stored, CancellationToken cancellationToken)
    {
        if (stored is null)
        {
            await DeriveAsync(password, new byte[SaltBytes], cancellationToken);
            return false;
        }

        if (stored is not [CurrentVersion, ..] || stored.Length != StoredBytes)
        {
            throw new ArgumentException("This is not a stored password.", nameof(stored));
        }

        byte[] salt = stored[1..(1 + SaltBytes)];
        byte[] actual = await DeriveAsync(password, salt, cancellationToken);
        return CryptographicOperations.FixedTimeEquals(actual, stored.AsSpan(1 + SaltBytes));
    }

    /// <summary>Must only be called when no password is being worked on any more.</summary>
    public void Dispose()
    {
        _places.Dispose();
    }

    private async Task<byte[]> DeriveAsync(string password, byte[] salt, CancellationToken cancellationToken)
    {
        await _places.WaitAsync(cancellationToken);
        try
        {
            return s_argon2id.DeriveBytes(password, salt, HashBytes);
        }
        finally
        {
            _places.Release();
        }
    }
}
