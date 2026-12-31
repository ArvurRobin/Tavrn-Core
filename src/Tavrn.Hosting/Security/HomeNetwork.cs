using System.Net;
using System.Net.Sockets;

namespace Tavrn.Hosting.Security;

/// <summary>Finds out which IP addresses belong together, for limits that count strangers.</summary>
internal static class HomeNetwork
{
    // One home network gets a whole /64 network of IPv6 addresses, so these count as one.
    private const int NetworkBytes = 8;

    /// <summary>Returns the same address for everyone in one home network.</summary>
    public static IPAddress Find(IPAddress address)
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
