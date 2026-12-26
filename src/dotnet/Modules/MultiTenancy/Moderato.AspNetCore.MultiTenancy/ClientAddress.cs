using System.Net;
using System.Net.Sockets;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>The address of a caller nobody knows yet.</summary>
public static class ClientAddress
{
    /// <summary>The key to count or limit calls per client address: an IPv4 address, also when it comes as IPv6, or the
    /// /64 network of an IPv6 address, because one connection can take any address in it. Empty without an address.
    /// </summary>
    public static string LimitKeyOf(IPAddress? address)
    {
        if (address is null)
            return "";

        if (address.IsIPv4MappedToIPv6)
            return address.MapToIPv4().ToString();

        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))
            : address.ToString();
    }
}
