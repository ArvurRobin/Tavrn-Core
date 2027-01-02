using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Tavrn.Protocol;

namespace Tavrn.Client;

/// <summary>
/// The encrypted way to one Node. Nothing is sent before the Node has proved that it has the key the app knows, so
/// neither a password nor a session key can reach someone who only pretends to be the Node.
/// </summary>
public sealed class NodeChannel : IDisposable
{
    private static readonly TimeSpan s_connectTimeout = TimeSpan.FromSeconds(15);

    private readonly NodeAddress _address;
    private readonly KeyFingerprint _expectedKey;
    private readonly SocketsHttpHandler _handler;

    // Set as soon as someone with another key has answered.
    private volatile bool _hasWrongKey;

    /// <param name="address">Where the Node is.</param>
    /// <param name="expectedKey">
    /// The key the Node must have: the remembered one, or the one that a person has just confirmed, see
    /// <see cref="ReadKeyAsync"/>.
    /// </param>
    public NodeChannel(NodeAddress address, KeyFingerprint expectedKey)
    {
        _address = address;
        _expectedKey = expectedKey;
        _handler = new SocketsHttpHandler
        {
            // The connection must lead to the Node itself. Nobody in between could prove to be it anyway.
            UseProxy = false,
            UseCookies = false,
            AllowAutoRedirect = false,
            ConnectTimeout = s_connectTimeout,
            ConnectCallback = (_, cancellationToken) => DialAsync(address, cancellationToken),
            SslOptions = CreateTlsOptions(Accepts),
        };
        Http = new HttpClient(_handler, disposeHandler: false)
        {
            // The name is only used to ask for the Node's own key. The connection goes to the address above.
            BaseAddress = new Uri($"https://{ConnectionRules.AppTlsName}"),
            Timeout = TimeSpan.FromSeconds(30),
        };
        Transfers = new HttpClient(_handler, disposeHandler: false)
        {
            BaseAddress = Http.BaseAddress,

            // A large file can take hours on a slow line. Whoever waits can give up.
            Timeout = Timeout.InfiniteTimeSpan,
        };
    }

    /// <summary>
    /// True if the last answer came from someone with another key. Either the Node was set up anew, or someone
    /// pretends to be the Node. Only a person can decide that.
    /// </summary>
    public bool HasWrongKey => _hasWrongKey;

    /// <summary>For requests to the REST API of the Node.</summary>
    internal HttpClient Http { get; }

    /// <summary>For files, which may take any time.</summary>
    internal HttpClient Transfers { get; }

    /// <summary>
    /// Asks a Node for its key, to compare it with the one from an invitation or to show it to a person. Sends nothing
    /// about the user.
    /// </summary>
    /// <exception cref="IOException">The connection was lost, or this is no Node.</exception>
    /// <exception cref="SocketException">The Node cannot be reached.</exception>
    /// <exception cref="AuthenticationException">This is no Node, or it is too old.</exception>
    public static async Task<KeyFingerprint> ReadKeyAsync(NodeAddress address, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(s_connectTimeout);
        await using Stream network = await DialAsync(address, timeout.Token);
        await using var encrypted = new SslStream(network);

        KeyFingerprint? key = null;
        SslClientAuthenticationOptions options = CreateTlsOptions(presentedKey =>
        {
            key = presentedKey;
            return true;
        });
        options.TargetHost = ConnectionRules.AppTlsName;
        await encrypted.AuthenticateAsClientAsync(options, timeout.Token);
        return key ?? throw new AuthenticationException("The other side has no key.");
    }

    /// <summary>Opens the WebSocket of the live connection.</summary>
    /// <exception cref="WebSocketException">It did not work. The socket then knows the answer of the Node.</exception>
    internal async Task ConnectAsync(ClientWebSocket socket, string sessionKey, CancellationToken cancellationToken)
    {
        socket.Options.SetRequestHeader("Authorization", $"Bearer {sessionKey}");
        socket.Options.CollectHttpResponseDetails = true;

        // Tavrn has its own signs of life, which also carry the event number.
        socket.Options.KeepAliveInterval = TimeSpan.Zero;

        var address = new Uri($"wss://{ConnectionRules.AppTlsName}{ConnectionRules.Path}");
        using var invoker = new HttpMessageInvoker(_handler, disposeHandler: false);
        await socket.ConnectAsync(address, invoker, cancellationToken);
    }

    /// <summary>Ends all connections to the Node.</summary>
    public void Dispose()
    {
        Http.Dispose();
        Transfers.Dispose();
        _handler.Dispose();
    }

    /// <summary>Returns the address of the Node.</summary>
    public override string ToString()
    {
        return _address.ToString();
    }

    private static async ValueTask<Stream> DialAsync(NodeAddress address, CancellationToken cancellationToken)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(address.Host, address.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static SslClientAuthenticationOptions CreateTlsOptions(Func<KeyFingerprint, bool> accepts)
    {
        return new SslClientAuthenticationOptions
        {
            EnabledSslProtocols = SslProtocols.Tls13,

            // The Node's certificate is signed by nobody, and its name and dates mean nothing. Only the key counts, and
            // the encryption itself proves that the other side has the secret half of it.
            RemoteCertificateValidationCallback = (_, certificate, _, _) =>
                certificate is X509Certificate2 current && accepts(KeyFingerprint.From(current)),
        };
    }

    private bool Accepts(KeyFingerprint key)
    {
        _hasWrongKey = key != _expectedKey;
        return !_hasWrongKey;
    }
}
