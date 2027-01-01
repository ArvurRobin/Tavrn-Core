using System.Net.WebSockets;
using Google.Protobuf;
using Tavrn.Protocol;
using Tavrn.Protocol.Messages;

namespace Tavrn.Client;

/// <summary>
/// Keeps an app connected to one Node. It connects again when the connection breaks, continues with the first event the
/// app has missed, and repeats requests that got no reply.
/// </summary>
public sealed class NodeClient
{
    // Covers everything from the first network packet to the hello of the Node.
    private static readonly TimeSpan s_openTimeout = TimeSpan.FromSeconds(30);

    private readonly NodeChannel _channel;
    private readonly string _sessionKey;
    private readonly INodeListener _listener;
    private readonly Lock _lock = new();
    private readonly Dictionary<uint, PendingRequest> _pending = [];

    // Only set while the Node accepts requests. Guarded by the lock, like the two fields below it.
    private LiveConnection? _connection;
    private uint _lastRequestId;
    private bool _hasEnded;

    private volatile SeenEvents? _seenEvents;
    private volatile bool _hasHeardSomething;

    /// <param name="channel">The way to the Node. It must stay open for as long as the client runs.</param>
    /// <param name="sessionKey">From the login, see <see cref="NodeLogin"/>.</param>
    /// <param name="seenEvents">Where the app stopped the last time it ran, or nothing.</param>
    /// <param name="listener">Learns what happens.</param>
    public NodeClient(NodeChannel channel, string sessionKey, SeenEvents? seenEvents, INodeListener listener)
    {
        _channel = channel;
        _sessionKey = sessionKey;
        _seenEvents = seenEvents;
        _listener = listener;
    }

    /// <summary>
    /// How far the app has followed the Node. Stored together with what the app remembers, it lets the next start
    /// continue from here.
    /// </summary>
    public SeenEvents? SeenEvents => _seenEvents;

    /// <summary>Connects, and stays connected until that makes no sense any more. It can only run once.</summary>
    /// <exception cref="OperationCanceledException">The app has stopped the client.</exception>
    public async Task<ClientEnd> RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            int failedTries = 0;
            while (true)
            {
                (bool wasConnected, ClientEnd? end) = await RunOnceAsync(cancellationToken);
                if (end is ClientEnd reason)
                {
                    return reason;
                }

                if (wasConnected)
                {
                    await _listener.OnDisconnectedAsync();
                }

                failedTries = wasConnected ? 0 : failedTries + 1;
                await Task.Delay(ReconnectWait.Choose(failedTries), cancellationToken);
            }
        }
        finally
        {
            CancelRequests();
        }
    }

    /// <summary>
    /// Changes the own username. If the connection breaks meanwhile, the request is repeated without changing it twice.
    /// </summary>
    /// <param name="newUsername">The new name.</param>
    /// <param name="code">From the authenticator app, or a backup code.</param>
    /// <param name="cancellationToken">Gives up waiting. The change may still happen.</param>
    public Task<Reply> ChangeUsernameAsync(string newUsername, string code, CancellationToken cancellationToken)
    {
        var change = new ChangeUsernameRequest { NewUsername = newUsername, Code = code };
        return ChangeAsync(new Request { ChangeUsername = change }, cancellationToken);
    }

    /// <summary>
    /// Sends a request that changes something, and waits for its reply. If the connection breaks meanwhile, the request
    /// is repeated without changing it twice.
    /// </summary>
    /// <param name="request">Its request ID and its action ID are chosen here.</param>
    /// <param name="cancellationToken">Gives up waiting. The change may still happen.</param>
    /// <exception cref="OperationCanceledException">The app gave up, or the client has ended.</exception>
    public Task<Reply> ChangeAsync(Request request, CancellationToken cancellationToken)
    {
        request.ActionId = ByteString.CopyFrom(ActionId.Create().ToByteArray());
        return SendAsync(request, cancellationToken);
    }

    /// <summary>
    /// Sends a request and waits for its reply, also across lost connections. A request that changes something needs an
    /// action ID, because it may arrive twice.
    /// </summary>
    /// <param name="request">Its request ID is chosen here.</param>
    /// <param name="cancellationToken">Gives up waiting. The Node may still carry the request out.</param>
    /// <exception cref="OperationCanceledException">The app gave up, or the client has ended.</exception>
    public async Task<Reply> SendAsync(Request request, CancellationToken cancellationToken)
    {
        PendingRequest pending;
        LiveConnection? connection;
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_hasEnded, this);
            request.RequestId = ++_lastRequestId;
            pending = new PendingRequest(request);
            _pending.Add(pending.Id, pending);

            // Without a connection, the request waits for the next one.
            connection = _connection;
        }

        try
        {
            if (connection is not null)
            {
                await TrySendAsync(connection, pending.Message, cancellationToken);
            }

            return await pending.Reply.WaitAsync(cancellationToken);
        }
        finally
        {
            lock (_lock)
            {
                _pending.Remove(pending.Id);
            }
        }
    }

    /// <summary>Shows others that the user is typing. Without a connection, nothing happens.</summary>
    /// <param name="typing">The place. Who is typing, the Node knows.</param>
    /// <param name="cancellationToken">Gives up sending.</param>
    public async Task ShowTypingAsync(Typing typing, CancellationToken cancellationToken)
    {
        LiveConnection? connection;
        lock (_lock)
        {
            connection = _connection;
        }

        if (connection is not null)
        {
            var message = new AppMessage { Signal = new AppSignal { Typing = typing } };
            await TrySendAsync(connection, message, cancellationToken);
        }
    }

    /// <summary>Breaks the current connection, as if the network had failed. The client then connects again.</summary>
    public void DropConnection()
    {
        lock (_lock)
        {
            _connection?.Abort();
        }
    }

    /// <summary>Runs one connection until it ends.</summary>
    /// <returns>Whether the Node said hello, and the reason if connecting again would not help.</returns>
    private async Task<(bool WasConnected, ClientEnd? End)> RunOnceAsync(CancellationToken cancellationToken)
    {
        using var connection = new LiveConnection();
        using var opening = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        opening.CancelAfter(s_openTimeout);
        bool wasConnected = false;
        try
        {
            if (!await connection.TryOpenAsync(_channel, _sessionKey, _seenEvents, opening.Token))
            {
                return (false, ClientEnd.SessionEnded);
            }

            NodeMessage? first = await connection.ReceiveAsync(opening.Token);
            if (first?.ContentCase != NodeMessage.ContentOneofCase.Hello)
            {
                return (false, FindEnd(first?.Goodbye));
            }

            wasConnected = true;
            await WelcomeAsync(connection, first.Hello, cancellationToken);
            return (true, await FollowAsync(connection, first.Hello, cancellationToken));
        }
        catch (Exception error) when (IsLostConnection(error, cancellationToken))
        {
            return (wasConnected, _channel.HasWrongKey ? ClientEnd.WrongKey : null);
        }
        finally
        {
            lock (_lock)
            {
                _connection = null;
            }
        }
    }

    private async Task WelcomeAsync(LiveConnection connection, NodeHello hello, CancellationToken cancellationToken)
    {
        await _listener.OnConnectedAsync(hello);
        if (!hello.IsResumed)
        {
            // The app has just learned that it must load everything anew, so it starts from here. Otherwise the missed
            // events come next and move the number.
            _seenEvents = new SeenEvents { LogId = hello.LogId, LastEventId = hello.LastEventId };
        }

        PendingRequest[] unanswered;
        lock (_lock)
        {
            // From here on, new requests go out at once. The ones from before are sent below, so each goes out once.
            _connection = connection;
            unanswered = [.. _pending.Values];
        }

        foreach (PendingRequest request in unanswered)
        {
            await connection.SendAsync(request.Message, cancellationToken);
        }
    }

    /// <summary>Receives messages and gives signs of life until the connection ends.</summary>
    private async Task<ClientEnd?> FollowAsync(
        LiveConnection connection,
        NodeHello hello,
        CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var pause = TimeSpan.FromSeconds(Math.Max(1, hello.SecondsBetweenSignsOfLife));
        Task signsOfLife = GiveSignsOfLifeAsync(connection, pause, stop.Token);
        try
        {
            while (true)
            {
                NodeMessage? message = await connection.ReceiveAsync(cancellationToken);
                if (message is null || message.ContentCase == NodeMessage.ContentOneofCase.Goodbye)
                {
                    return FindEnd(message?.Goodbye);
                }

                await HandleAsync(message);
                _hasHeardSomething = true;
            }
        }
        finally
        {
            // Aborted, so that a sign of life that is stuck in a broken network does not hold up the next connection.
            connection.Abort();
            await stop.CancelAsync();
            await signsOfLife;
        }
    }

    private async Task HandleAsync(NodeMessage message)
    {
        switch (message.ContentCase)
        {
            case NodeMessage.ContentOneofCase.Event:
                await _listener.OnEventAsync(message.Event);
                MoveTo(message.Event.EventId);
                break;

            case NodeMessage.ContentOneofCase.Reply:
                lock (_lock)
                {
                    _pending.GetValueOrDefault(message.Reply.RequestId)?.Complete(message.Reply);
                }

                break;

            case NodeMessage.ContentOneofCase.Signal:
                if (message.Signal.SignOfLife is NodeSignOfLife sign)
                {
                    MoveTo(sign.LastEventId);
                }
                else
                {
                    await _listener.OnSignalAsync(message.Signal);
                }

                break;

            default:
                // From a newer Node. This version does not need it.
                break;
        }
    }

    private void MoveTo(ulong eventId)
    {
        // Set before the first event arrives, see WelcomeAsync.
        _seenEvents = new SeenEvents { LogId = _seenEvents!.LogId, LastEventId = eventId };
    }

    /// <summary>
    /// Regularly shows the Node that the app is there, and notices when the Node is not: a broken network often gives
    /// no error, only silence.
    /// </summary>
    private async Task GiveSignsOfLifeAsync(LiveConnection connection, TimeSpan pause, CancellationToken stop)
    {
        try
        {
            // The first round has no question that the Node could have left unanswered.
            _hasHeardSomething = true;
            var sign = new AppMessage { Signal = new AppSignal { SignOfLife = new AppSignOfLife() } };
            using var timer = new PeriodicTimer(pause);
            while (await timer.WaitForNextTickAsync(stop))
            {
                if (!_hasHeardSomething)
                {
                    connection.Abort();
                    return;
                }

                _hasHeardSomething = false;
                await TrySendAsync(connection, sign, stop);
            }
        }
        catch (OperationCanceledException)
        {
            // The connection has ended for another reason.
        }
    }

    /// <summary>
    /// Sends a message. If the connection is lost, whoever receives messages notices it and connects again.
    /// </summary>
    private static async Task TrySendAsync(
        LiveConnection connection,
        AppMessage message,
        CancellationToken cancellationToken)
    {
        try
        {
            await connection.SendAsync(message, cancellationToken);
        }
        catch (Exception error) when (IsLostConnection(error, cancellationToken))
        {
            connection.Abort();
        }
    }

    /// <summary>Tells a broken connection from a mistake in the program and from being stopped by the app.</summary>
    private static bool IsLostConnection(Exception error, CancellationToken cancellationToken)
    {
        return !cancellationToken.IsCancellationRequested
            && error is WebSocketException or IOException or ObjectDisposedException or OperationCanceledException;
    }

    private static ClientEnd? FindEnd(Goodbye? goodbye)
    {
        return goodbye?.Reason switch
        {
            GoodbyeReason.SessionEnded => ClientEnd.SessionEnded,
            GoodbyeReason.AppOutdated => ClientEnd.AppOutdated,
            GoodbyeReason.NodeOutdated => ClientEnd.NodeOutdated,
            // Everything else passes, or can only be found out by trying again.
            _ => null,
        };
    }

    private void CancelRequests()
    {
        lock (_lock)
        {
            _hasEnded = true;
            foreach (PendingRequest request in _pending.Values)
            {
                request.Cancel();
            }
        }
    }
}
