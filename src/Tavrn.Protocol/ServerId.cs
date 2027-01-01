using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace Tavrn.Protocol;

/// <summary>
/// Identifies one Server on a Node, for as long as the Server exists. It is random, so nobody can guess the ID of a
/// hidden Server.
/// </summary>
public readonly record struct ServerId
{
    private const int Length = 16;

    private readonly Guid _value;

    private ServerId(Guid value)
    {
        _value = value;
    }

    /// <summary>Creates the ID of a new Server.</summary>
    public static ServerId Create()
    {
        Span<byte> bytes = stackalloc byte[Length];
        RandomNumberGenerator.Fill(bytes);
        return new ServerId(new Guid(bytes));
    }

    /// <summary>Reads an ID from a message or from the database.</summary>
    public static bool TryRead(ReadOnlySpan<byte> bytes, out ServerId id)
    {
        bool hasRightLength = bytes.Length == Length;
        id = hasRightLength ? new ServerId(new Guid(bytes)) : default;
        return hasRightLength;
    }

    /// <summary>The ID as it is sent and stored.</summary>
    public byte[] ToByteArray()
    {
        return _value.ToByteArray();
    }

    /// <summary>The ID as part of a web address.</summary>
    public override string ToString()
    {
        return Convert.ToHexStringLower(_value.ToByteArray());
    }

    /// <summary>Reads what <see cref="ToString"/> wrote.</summary>
    public static bool TryParse([NotNullWhen(true)] string? text, out ServerId id)
    {
        Span<byte> bytes = stackalloc byte[Length];
        bool isHex = text?.Length == 2 * Length
            && Convert.FromHexString(text, bytes, out _, out _) == OperationStatus.Done;
        id = isHex ? new ServerId(new Guid(bytes)) : default;
        return isHex;
    }
}
