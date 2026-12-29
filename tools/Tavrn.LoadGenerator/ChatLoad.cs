using System.Buffers.Binary;
using System.Diagnostics;
using System.Net.WebSockets;

namespace Tavrn.LoadGenerator;

/// <summary>
/// Opens many connections, sends messages at a steady pace and measures how long each one takes to reach everyone.
/// </summary>
/// <remarks>
/// It expects a Server that passes every message on to all connections. Until Tavrn's message format exists, a
/// message is only the time when it was due, followed by filler up to the size of a normal chat message.
/// </remarks>
internal sealed class ChatLoad
{
    private const int MessageBytes = 100;

    // Timers are not exact. Sending what is due every few milliseconds still keeps the average pace.
    private static readonly TimeSpan s_sendInterval = TimeSpan.FromMilliseconds(5);
    private static readonly TimeSpan s_silenceThatEndsTheWait = TimeSpan.FromSeconds(3);

    private readonly LoadOptions _options;
    private readonly DelayStatistics _delays = new();

    public ChatLoad(LoadOptions options)
    {
        _options = options;
    }

    public async Task<LoadResult> RunAsync(CancellationToken cancellationToken)
    {
        var connections = new List<ClientWebSocket>(_options.Connections);
        using var stopReceiving = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var receivers = new List<Task>(_options.Connections);

        try
        {
            for (int i = 0; i < _options.Connections; i++)
            {
                ClientWebSocket connection = await ConnectAsync(cancellationToken);
                connections.Add(connection);
                receivers.Add(ReceiveAsync(connection, stopReceiving.Token));
            }

            using ProcessUsage? usage = _options.ProcessId is int processId ? new ProcessUsage(processId) : null;
            long sent = await SendAsync(connections, cancellationToken);
            UsageResult? usageResult = usage?.Read();

            long expected = sent * _options.Connections;
            await WaitForLateMessagesAsync(expected, cancellationToken);

            return new LoadResult(
                sent,
                _delays.Count(),
                expected,
                _delays.Percentile(0.5),
                _delays.Percentile(0.99),
                usageResult);
        }
        finally
        {
            await stopReceiving.CancelAsync();
            await Task.WhenAll(receivers);
            connections.ForEach(connection => connection.Dispose());
        }
    }

    private async Task<ClientWebSocket> ConnectAsync(CancellationToken cancellationToken)
    {
        var connection = new ClientWebSocket();
        try
        {
            // A proxy in between would be measured as well.
            connection.Options.Proxy = null;
            await connection.ConnectAsync(_options.Address, cancellationToken);
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>Sends at the chosen pace, taking turns between the connections, and returns the number sent.</summary>
    private async Task<long> SendAsync(List<ClientWebSocket> connections, CancellationToken cancellationToken)
    {
        byte[] message = new byte[MessageBytes];
        long total = (long)(_options.MessagesPerSecond * _options.Duration.TotalSeconds);
        long ticksPerMessage = Stopwatch.Frequency / _options.MessagesPerSecond;
        long start = Stopwatch.GetTimestamp();
        long sent = 0;

        using var timer = new PeriodicTimer(s_sendInterval);
        while (sent < total)
        {
            await timer.WaitForNextTickAsync(cancellationToken);

            long now = Stopwatch.GetTimestamp();
            while (sent < total && start + (sent * ticksPerMessage) <= now)
            {
                // The time the message was due, not the time it left. Otherwise a stuck Server would hold back the
                // messages after it and look faster than it is.
                BinaryPrimitives.WriteInt64LittleEndian(message, start + (sent * ticksPerMessage));

                ClientWebSocket connection = connections[(int)(sent % connections.Count)];
                await connection.SendAsync(message, WebSocketMessageType.Binary, endOfMessage: true, cancellationToken);
                sent++;
            }
        }

        return sent;
    }

    /// <summary>Records the delay of every message until it is stopped or the Server ends the connection.</summary>
    private async Task ReceiveAsync(ClientWebSocket connection, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[MessageBytes];
        try
        {
            while (true)
            {
                int length = 0;
                ValueWebSocketReceiveResult part;
                do
                {
                    part = await connection.ReceiveAsync(buffer.AsMemory(length), cancellationToken);
                    if (part.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }

                    length += part.Count;
                }
                while (!part.EndOfMessage && length < buffer.Length);

                _delays.Record(Stopwatch.GetElapsedTime(BinaryPrimitives.ReadInt64LittleEndian(buffer)));
            }
        }
        catch (Exception error) when (error is OperationCanceledException or WebSocketException)
        {
            // Stopping is normal. A lost connection shows up in the result, because its messages are missing.
        }
    }

    /// <summary>Waits until everything has arrived, or until nothing new has arrived for a while.</summary>
    private async Task WaitForLateMessagesAsync(long expected, CancellationToken cancellationToken)
    {
        long received = _delays.Count();
        long lastArrival = Stopwatch.GetTimestamp();

        while (received < expected && Stopwatch.GetElapsedTime(lastArrival) < s_silenceThatEndsTheWait)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);

            long receivedNow = _delays.Count();
            if (receivedNow > received)
            {
                received = receivedNow;
                lastArrival = Stopwatch.GetTimestamp();
            }
        }
    }
}
