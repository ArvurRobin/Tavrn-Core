using System.Net;

namespace Tavrn.Hosting.Security;

/// <summary>
/// Limits how many connections one IP address can hold at the same time, so that a single attacker cannot occupy all
/// of them. The addresses are only kept in memory, and only while they are connected.
/// </summary>
public sealed class ConnectionLimit
{
    private readonly Lock _lock = new();
    private readonly Dictionary<IPAddress, int> _counts = [];
    private volatile int _mostPerAddress;

    /// <param name="mostPerAddress">How many connections one address can hold.</param>
    public ConnectionLimit(int mostPerAddress)
    {
        _mostPerAddress = mostPerAddress;
    }

    /// <summary>
    /// How many connections one address can hold. A lower number closes nothing, it only counts for new connections.
    /// </summary>
    public int MostPerAddress
    {
        get => _mostPerAddress;
        set => _mostPerAddress = value;
    }

    /// <summary>Counts a new connection. If this returns true, <see cref="Leave"/> must follow at its end.</summary>
    /// <returns>False if the address already holds as many as it can.</returns>
    public bool TryEnter(IPAddress address)
    {
        // The same machine is not limited. A program that passes on the connections of many people runs there, and
        // whoever controls the machine does not need connections to harm the program.
        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        IPAddress network = HomeNetwork.Find(address);
        lock (_lock)
        {
            int count = _counts.GetValueOrDefault(network);
            if (count >= _mostPerAddress)
            {
                return false;
            }

            _counts[network] = count + 1;
            return true;
        }
    }

    /// <summary>Forgets a connection that has ended.</summary>
    public void Leave(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
        {
            return;
        }

        IPAddress network = HomeNetwork.Find(address);
        lock (_lock)
        {
            int count = _counts.GetValueOrDefault(network);
            if (count > 1)
            {
                _counts[network] = count - 1;
            }
            else
            {
                _counts.Remove(network);
            }
        }
    }
}
