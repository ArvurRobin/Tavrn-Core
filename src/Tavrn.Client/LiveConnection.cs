using System.Net;
using System.Net.WebSockets;
using Google.Protobuf;
using Tavrn.Protocol;
using Tavrn.Protocol.Messages;

namespace Tavrn.Client;

/// <summary>
/// One live connection to a Node, from connecting until it breaks. It never connects again by itself.
/// </summary>
internal sealed class LiveConnection : IDisposable
{
    private readonly ClientWebSocket _socket = new();

    // A WebSocket can send only one message at a time.
    private readonly SemaphoreSlim _sendTurn = new(1);

    /// <summary>Tells a broken connection from a mistake in the program and from being stopped by the app.</summary>
    public static bool IsLost(Exception error, CancellationToken cancellationToken)
    {
        return !cancellationToken.IsCancellationRequested
            && error is WebSocketException or IOException or ObjectDisposedException or OperationCanceledException;
    }

    /// <summary>Connects and sends the hello. The answer of the Node is the first message to receive.</summary>
    /// <returns>False if the Node does not know the session key.</returns>
    /// <exception cref="WebSocketException">The Node cannot be reached or refuses the connection.</exception>
    public async Task<bool> TryOpenAsync(
        NodeChannel channel,
        string sessionKey,
        SeenEvents? seenEvents,
        CancellationToken cancellationToken)
    {
        try
        {
            await channel.ConnectAsync(_socket, sessionKey, cancellationToken);
        }
        catch (WebSocketException) when (_socket.HttpStatusCode == HttpStatusCode.Unauthorized)
        {
            return false;
        }

        var hello = new AppHello
        {
            ProtocolVersion = ProtocolVersion.Current,
            OldestProtocolVersion = ProtocolVersion.OldestSupported,
            SeenEvents = seenEvents,
        };
        await SendAsync(new AppMessage { Hello = hello }, cancellationToken);
        return true;
    }

    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Gives up waiting for the messages before this one.</param>
    /// <exception cref="WebSocketException">The connection is lost.</exception>
    public async Task SendAsync(AppMessage message, CancellationToken cancellationToken)
    {
        byte[] bytes = message.ToByteArray();
        await _sendTurn.WaitAsync(cancellationToken);
        try
        {
            // Not cancelled halfway, because half a message makes the whole connection unusable.
            await _socket.SendAsync(
                bytes,
                WebSocketMessageType.Binary,
                endOfMessage: true,
                CancellationToken.None);
        }
        finally
        {
            _sendTurn.Release();
        }
    }

    /// <summary>
    /// Sends a message. If the connection is lost, whoever receives messages notices it and connects again.
    /// </summary>
    public async Task TrySendAsync(AppMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await SendAsync(message, cancellationToken);
        }
        catch (Exception error) when (IsLost(error, cancellationToken))
        {
            Abort();
        }
    }

    /// <summary>Waits for the next message.</summary>
    /// <returns>Nothing if the Node has ended the connection or sends nonsense.</returns>
    /// <exception cref="WebSocketException">The connection is lost.</exception>
    public async Task<NodeMessage?> ReceiveAsync(CancellationToken cancellationToken)
    {
        ReceiveResult<NodeMessage> result = await MessageReceiver.ReceiveAsync(
            _socket,
            NodeMessage.Parser,
            ConnectionRules.LargestNodeMessageBytes,
            cancellationToken);
        return result.Message;
    }

    /// <summary>
    /// Ends the connection at once, without telling the Node. Whoever waits for a message gets an error.
    /// </summary>
    public void Abort()
    {
        _socket.Abort();
    }

    public void Dispose()
    {
        // The turn is not disposed: a sender that has just lost the connection may still be about to give it back.
        _socket.Dispose();
    }
}
