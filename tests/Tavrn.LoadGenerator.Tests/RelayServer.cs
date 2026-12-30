using System.Collections.Concurrent;
using System.Net.WebSockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Tavrn.LoadGenerator.Tests;

/// <summary>A stand-in for the Tavrn Server that passes every message on to all connections.</summary>
internal sealed class RelayServer : IAsyncDisposable
{
    private readonly ConcurrentDictionary<WebSocket, SemaphoreSlim> _connections = new();
    private readonly WebApplication _application;
    private readonly bool _losesMessages;

    private RelayServer(WebApplication application, bool losesMessages)
    {
        _application = application;
        _losesMessages = losesMessages;
    }

    public Uri Address { get; private set; } = new("ws://127.0.0.1");

    public static async Task<RelayServer> StartAsync(bool losesMessages, CancellationToken cancellationToken)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        // Port 0 lets the system choose a free one.
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        WebApplication application = builder.Build();
        var server = new RelayServer(application, losesMessages);
        application.UseWebSockets();
        application.Run(server.HandleAsync);
        await application.StartAsync(cancellationToken);

        server.Address = new UriBuilder(application.Urls.Single()) { Scheme = "ws" }.Uri;
        return server;
    }

    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
    }

    private async Task HandleAsync(HttpContext context)
    {
        using WebSocket connection = await context.WebSockets.AcceptWebSocketAsync();
        _connections[connection] = new SemaphoreSlim(1);
        byte[] buffer = new byte[1024];
        try
        {
            while (true)
            {
                WebSocketReceiveResult part = await connection.ReceiveAsync(buffer, context.RequestAborted);
                if (part.MessageType == WebSocketMessageType.Close)
                {
                    return;
                }

                if (!_losesMessages)
                {
                    await SendToEveryoneAsync(buffer.AsMemory(0, part.Count), context.RequestAborted);
                }
            }
        }
        catch (Exception error) when (error is WebSocketException or OperationCanceledException)
        {
            // The load generator ends its connections without saying goodbye.
        }
        finally
        {
            _connections.TryRemove(connection, out _);
        }
    }

    private async Task SendToEveryoneAsync(ReadOnlyMemory<byte> message, CancellationToken cancellationToken)
    {
        foreach ((WebSocket connection, SemaphoreSlim turn) in _connections)
        {
            // A connection can send only one message at a time.
            await turn.WaitAsync(cancellationToken);
            try
            {
                await connection.SendAsync(message, WebSocketMessageType.Binary, true, cancellationToken);
            }
            finally
            {
                turn.Release();
            }
        }
    }
}
