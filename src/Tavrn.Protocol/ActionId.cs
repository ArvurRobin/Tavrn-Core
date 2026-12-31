using System.Diagnostics.CodeAnalysis;
using Google.Protobuf;

namespace Tavrn.Protocol;

/// <summary>
/// Names one change that an app asks for. The app keeps it when it repeats the request after a lost connection, so the
/// Node recognises the repeat and does not make the change twice.
/// </summary>
/// <param name="Value">A random number.</param>
public readonly record struct ActionId(Guid Value)
{
    private const int LengthBytes = 16;

    /// <summary>Creates the ID for a new change.</summary>
    public static ActionId Create()
    {
        return new ActionId(Guid.NewGuid());
    }

    /// <summary>Reads the ID from a request.</summary>
    /// <returns>False if it is missing or has the wrong length.</returns>
    public static bool TryRead(ByteString bytes, [NotNullWhen(true)] out ActionId? id)
    {
        id = bytes.Length == LengthBytes ? new ActionId(new Guid(bytes.Span)) : null;
        return id is not null;
    }

    /// <summary>Returns the ID the way it is sent and stored.</summary>
    public byte[] ToByteArray()
    {
        return Value.ToByteArray();
    }
}
