using System.Net;
using System.Net.Sockets;

namespace Tavrn.Hosting.Security;

/// <summary>
/// Limits how often strangers from one IP address may do something, such as signing up. The addresses are only kept
/// in memory, and all of them are forgotten when a period ends.
/// </summary>
public sealed class AddressLimit
{
    // Needs a few megabytes at most. More addresses than this within one period are an attack from many machines.
    private const int MostAddresses = 20_000;

    // One home network gets a whole /64 network of IPv6 addresses, so these count as one.
    private const int NetworkBytes = 8;

    private readonly int _mostPerAddress;
    private readonly TimeSpan _period;
    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private readonly Dictionary<IPAddress, int> _counts = [];
    private DateTimeOffset _periodEnd;

    /// <param name="mostPerAddress">How often one address may do it within a period.</param>
    /// <param name="period">All addresses share the same period, so no timer is needed for each.</param>
    /// <param name="time">The clock, which tests replace.</param>
    public AddressLimit(int mostPerAddress, TimeSpan period, TimeProvider time)
    {
        _mostPerAddress = mostPerAddress;
        _period = period;
        _time = time;
    }

    /// <summary>Counts one more try from this address.</summary>
    /// <returns>
    /// False if the address has used up its tries, or if too many different addresses came within this period.
    /// </returns>
    public bool TryCount(IPAddress address)
    {
        IPAddress network = FindNetwork(address);
        lock (_lock)
        {
            ForgetAfterPeriod();
            int count = _counts.GetValueOrDefault(network);
            if (count >= _mostPerAddress || (count == 0 && _counts.Count >= MostAddresses))
            {
                return false;
            }

            _counts[network] = count + 1;
            return true;
        }
    }

    private void ForgetAfterPeriod()
    {
        DateTimeOffset now = _time.GetUtcNow();
        if (now < _periodEnd)
        {
            return;
        }

        _counts.Clear();
        _counts.TrimExcess();
        _periodEnd = now + _period;
    }

    private static IPAddress FindNetwork(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address;
        }

        byte[] bytes = address.GetAddressBytes();
        bytes.AsSpan(NetworkBytes).Clear();
        return new IPAddress(bytes);
    }
}
