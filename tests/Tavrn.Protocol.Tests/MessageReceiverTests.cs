using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using Google.Protobuf;
using Tavrn.Protocol.Messages;
using Xunit;

namespace Tavrn.Protocol.Tests;

public sealed class MessageReceiverTests : IDisposable
{
    private const int LargestBytes = 10_000;

    private readonly TcpClient _senderSide = new();
    private readonly TcpClient _receiverSide;
    private readonly WebSocket _sender;
    private readonly WebSocket _receiver;

    public MessageReceiverTests()
    {
        using var listener = new TcpListener(IPAddress.Loopback, port: 0);
        listener.Start();
        _senderSide.Connect((IPEndPoint)listener.LocalEndpoint);
        _receiverSide = listener.AcceptTcpClient();

        _sender = WebSocket.CreateFromStream(_senderSide.GetStream(), new WebSocketCreationOptions());
        _receiver = WebSocket.CreateFromStream(
            _receiverSide.GetStream(),
            new WebSocketCreationOptions { IsServer = true });
    }

    private static CancellationToken TestEnd => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _sender.Dispose();
        _receiver.Dispose();
        _senderSide.Dispose();
        _receiverSide.Dispose();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(4_096)]
    [InlineData(9_000)]
    public async Task Message_OfAnyAllowedSize_ArrivesWhole(int nameLength)
    {
        AppMessage sent = CreateMessage(nameLength);
        await SendAsync(sent.ToByteArray());

        ReceiveResult<AppMessage> result = await ReceiveAsync();

        Assert.Equal(ReceiveOutcome.Received, result.Outcome);
        Assert.Equal(sent, result.Message);
    }

    [Fact]
    public async Task Message_InSeveralParts_ArrivesWhole()
    {
        AppMessage sent = CreateMessage(6_000);
        byte[] bytes = sent.ToByteArray();
        for (int start = 0; start < bytes.Length; start += 1_000)
        {
            int end = Math.Min(start + 1_000, bytes.Length);
            await _sender.SendAsync(
                bytes.AsMemory(start..end),
                WebSocketMessageType.Binary,
                endOfMessage: end == bytes.Length,
                TestEnd);
        }

        Assert.Equal(sent, (await ReceiveAsync()).Message);
    }

    [Fact]
    public async Task Message_LargerThanAllowed_IsNotReadToItsEnd()
    {
        await SendAsync(new byte[LargestBytes * 5]);

        Assert.Equal(ReceiveOutcome.TooLarge, (await ReceiveAsync()).Outcome);
    }

    [Fact]
    public async Task Nonsense_IsNoMessage()
    {
        await SendAsync([0xFF, 0xFF, 0xFF]);

        Assert.Equal(ReceiveOutcome.Invalid, (await ReceiveAsync()).Outcome);
    }

    [Fact]
    public async Task Close_InTheMiddleOfAMessage_IsAClose()
    {
        byte[] half = CreateMessage(100).ToByteArray()[..50];
        await _sender.SendAsync(half, WebSocketMessageType.Binary, endOfMessage: false, TestEnd);
        await _sender.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, TestEnd);

        Assert.Equal(ReceiveOutcome.Closed, (await ReceiveAsync()).Outcome);
    }

    [Fact]
    public async Task Message_WithAnUnknownPart_IsStillRead()
    {
        // Field 1000 with the value 1, as a newer app might send it.
        byte[] unknownPart = [0xC0, 0x3E, 0x01];
        await SendAsync([.. CreateMessage(10).ToByteArray(), .. unknownPart]);

        Assert.Equal("aaaaaaaaaa", (await ReceiveAsync()).Message?.Request.ChangeUsername.NewUsername);
    }

    private static AppMessage CreateMessage(int nameLength)
    {
        var change = new ChangeUsernameRequest { NewUsername = new string('a', nameLength) };
        return new AppMessage { Request = new Request { RequestId = 1, ChangeUsername = change } };
    }

    private async Task SendAsync(byte[] bytes)
    {
        await _sender.SendAsync(bytes, WebSocketMessageType.Binary, endOfMessage: true, TestEnd);
    }

    private ValueTask<ReceiveResult<AppMessage>> ReceiveAsync()
    {
        return MessageReceiver.ReceiveAsync(_receiver, AppMessage.Parser, LargestBytes, TestEnd);
    }
}
