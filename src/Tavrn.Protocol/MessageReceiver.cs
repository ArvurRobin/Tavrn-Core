using System.Buffers;
using System.Net.WebSockets;
using Google.Protobuf;

namespace Tavrn.Protocol;

/// <summary>Reads whole messages from a live connection.</summary>
public static class MessageReceiver
{
    // Holds nearly every message. Larger ones move to a larger buffer.
    private const int FirstBufferBytes = 4 * 1024;

    /// <summary>Waits for the next message. Only one call at a time may wait on a connection.</summary>
    /// <param name="socket">The connection.</param>
    /// <param name="parser">Knows the kind of message that the other side sends.</param>
    /// <param name="largestBytes">More than this is not read.</param>
    /// <param name="cancellationToken">Gives up waiting, which also ends the connection.</param>
    /// <exception cref="WebSocketException">The connection is lost.</exception>
    public static async ValueTask<ReceiveResult<T>> ReceiveAsync<T>(
        WebSocket socket,
        MessageParser<T> parser,
        int largestBytes,
        CancellationToken cancellationToken)
        where T : class, IMessage<T>
    {
        // Waits without a buffer until something arrives. A Node has thousands of connections, and nearly all of them
        // are idle at any moment.
        ValueWebSocketReceiveResult part = await socket.ReceiveAsync(Memory<byte>.Empty, cancellationToken);
        if (part.MessageType != WebSocketMessageType.Binary)
        {
            return new ReceiveResult<T>(ToOutcome(part.MessageType));
        }

        byte[] buffer = ArrayPool<byte>.Shared.Rent(Math.Min(FirstBufferBytes, largestBytes));
        try
        {
            int length = 0;
            while (!part.EndOfMessage)
            {
                if (length == buffer.Length)
                {
                    if (length >= largestBytes)
                    {
                        return new ReceiveResult<T>(ReceiveOutcome.TooLarge);
                    }

                    buffer = Enlarge(buffer);
                }

                part = await socket.ReceiveAsync(buffer.AsMemory(length), cancellationToken);
                if (part.MessageType == WebSocketMessageType.Close)
                {
                    // In the middle of a message, so what has arrived so far is worthless.
                    return new ReceiveResult<T>(ReceiveOutcome.Closed);
                }

                length += part.Count;
            }

            return length > largestBytes
                ? new ReceiveResult<T>(ReceiveOutcome.TooLarge)
                : Parse(parser, buffer.AsSpan(0, length));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static ReceiveOutcome ToOutcome(WebSocketMessageType type)
    {
        return type == WebSocketMessageType.Close ? ReceiveOutcome.Closed : ReceiveOutcome.Invalid;
    }

    private static byte[] Enlarge(byte[] buffer)
    {
        byte[] larger = ArrayPool<byte>.Shared.Rent(buffer.Length * 2);
        buffer.CopyTo(larger, 0);
        ArrayPool<byte>.Shared.Return(buffer);
        return larger;
    }

    private static ReceiveResult<T> Parse<T>(MessageParser<T> parser, ReadOnlySpan<byte> bytes)
        where T : class, IMessage<T>
    {
        try
        {
            return new ReceiveResult<T>(ReceiveOutcome.Received, parser.ParseFrom(bytes));
        }
        catch (InvalidProtocolBufferException)
        {
            return new ReceiveResult<T>(ReceiveOutcome.Invalid);
        }
    }
}
