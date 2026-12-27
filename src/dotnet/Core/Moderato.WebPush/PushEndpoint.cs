using System.Net;
using System.Net.Sockets;

namespace Moderato.WebPush;

// The address of a push service comes from the browser, so it is not trusted: only https on port 443,
// never an internal address.
internal static class PushEndpoint
{
    public static Uri Parse(string endpoint)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.Port != 443
            || uri.UserInfo.Length > 0)
            throw new ArgumentException("The push address must be an https address on port 443.", nameof(endpoint));

        var host = uri.IdnHost;
        if (IPAddress.TryParse(host.Trim('[', ']'), out var address))
        {
            if (!IsPublic(address))
                throw new ArgumentException("The push address must not be an internal address.", nameof(endpoint));
        }
        else if (!host.Contains('.', StringComparison.Ordinal)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The push address must be a public host name.", nameof(endpoint));

        return uri;
    }

    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
            return false;

        var b = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            return !(b[0] is 0 or 10 or 127
                || (b[0] == 100 && b[1] is >= 64 and <= 127)
                || (b[0] == 169 && b[1] == 254)
                || (b[0] == 172 && b[1] is >= 16 and <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 192 && b[1] == 0 && b[2] == 0)
                || (b[0] == 198 && b[1] is 18 or 19)
                || b[0] >= 224);
        }

        // Only global unicast 2000::/3, minus 6to4 (2002::/16), Teredo (2001::/32) and documentation (2001:db8::/32):
        // NAT64 (64:ff9b::/96, 64:ff9b:1::/48) and IPv4-compatible forms embed an IPv4 address and stay out.
        return (b[0] & 0xE0) == 0x20
            && !(b[0] == 0x20 && b[1] == 0x02)
            && !(b[0] == 0x20 && b[1] == 0x01 && b[2] == 0 && b[3] == 0)
            && !(b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0D && b[3] == 0xB8);
    }

    // Resolves a name; throws when any answer is internal.
    public static async Task<IPAddress[]> ResolvePublicAsync(string host, CancellationToken cancellationToken)
    {
        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
        if (addresses.Length == 0 || !addresses.All(IsPublic))
            throw new HttpRequestException("The push address resolves to an internal address.");

        return addresses;
    }

    // Connects only to public addresses, also after the name is resolved (a name can point inward).
    public static async ValueTask<Stream> ConnectPublicAsync(
        SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        var allowed = await ResolvePublicAsync(context.DnsEndPoint.Host, cancellationToken).ConfigureAwait(false);

#pragma warning disable CA2000 // Owned by the returned NetworkStream; disposed here when connecting fails.
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
#pragma warning restore CA2000
        try
        {
            await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, cancellationToken).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
