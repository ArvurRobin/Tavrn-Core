using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Tavrn.Client;

/// <summary>Where a Node can be reached.</summary>
/// <param name="Host">A domain name or an IP address. IPv6 addresses are without brackets.</param>
/// <param name="Port">The one port of the Node.</param>
public sealed record NodeAddress(string Host, int Port)
{
    /// <summary>The port of a Node whose Node Admin has not chosen another one.</summary>
    public const int DefaultPort = 8080;

    /// <summary>Reads what a person typed, for example "example.org", "example.org:9000" or "[::1]:9000".</summary>
    /// <returns>False if it cannot be an address.</returns>
    public static bool TryParse(string? text, [NotNullWhen(true)] out NodeAddress? address)
    {
        address = null;
        string tidy = text?.Trim() ?? "";

        // Everything that belongs to a web address but not to the address of a Node would silently be ignored.
        if (tidy == "" || tidy.AsSpan().ContainsAny("/?#@\\")
            || !Uri.TryCreate($"tavrn://{tidy}", UriKind.Absolute, out Uri? uri)
            || uri.Host == "")
        {
            return false;
        }

        int port = uri.IsDefaultPort ? DefaultPort : uri.Port;
        if (port == 0)
        {
            return false;
        }

        address = new NodeAddress(uri.DnsSafeHost, port);
        return true;
    }

    /// <summary>Returns the address in the form in which people type it.</summary>
    public override string ToString()
    {
        string host = Host.Contains(':', StringComparison.Ordinal) ? $"[{Host}]" : Host;
        return string.Create(CultureInfo.InvariantCulture, $"{host}:{Port}");
    }
}
