using Tavrn.Protocol.Messages;

namespace Tavrn.Client;

/// <summary>
/// Learns from a <see cref="NodeClient"/> what happens on the Node. The calls come one after the other, and the next
/// one waits until the last one is finished.
/// </summary>
/// <remarks>
/// A listener must not wait for the reply to a request in here, because the reply arrives the same way and would wait
/// for the listener.
/// </remarks>
public interface INodeListener
{
    /// <summary>
    /// The live connection is there, for the first time or again. Unless <see cref="NodeHello.IsResumed"/> is true,
    /// everything the app remembers about the Node is out of date.
    /// </summary>
    Task OnConnectedAsync(NodeHello hello);

    /// <summary>
    /// Something has changed. The event only counts as seen once this has finished. If the connection breaks before,
    /// the same event can come again.
    /// </summary>
    Task OnEventAsync(Event change);

    /// <summary>
    /// Something short-lived has happened, such as someone typing. It never comes again, and a new connection starts
    /// without knowing any of it.
    /// </summary>
    Task OnSignalAsync(NodeSignal signal);

    /// <summary>The live connection is lost, and the client will connect again by itself.</summary>
    Task OnDisconnectedAsync();
}
