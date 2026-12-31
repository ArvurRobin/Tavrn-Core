using System.Security.Cryptography;

namespace Tavrn.Hosting.Security;

/// <summary>
/// Bytes that nobody else may see, such as a key. They are wiped from memory when they are no longer needed, and
/// can never end up in a log by accident.
/// </summary>
public sealed class Secret : IDisposable
{
    private readonly byte[] _bytes;

    /// <param name="bytes">Belongs to this object from now on, and is wiped with it.</param>
    public Secret(byte[] bytes)
    {
        _bytes = bytes;
    }

    /// <summary>The secret itself. Copies of it must be wiped by whoever makes them.</summary>
    public ReadOnlySpan<byte> Bytes => _bytes;

    /// <summary>Creates a new random secret.</summary>
    public static Secret CreateRandom(int lengthBytes)
    {
        return new Secret(RandomNumberGenerator.GetBytes(lengthBytes));
    }

    /// <summary>Always "hidden", so that the secret cannot be written somewhere by accident.</summary>
    public override string ToString()
    {
        return "hidden";
    }

    /// <summary>Wipes the secret from memory.</summary>
    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(_bytes);
    }
}
