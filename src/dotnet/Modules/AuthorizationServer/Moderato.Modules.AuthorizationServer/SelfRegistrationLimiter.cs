using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Moderato.Modules.AuthorizationServer;

// Anybody may register a client, without signing in. Runs inside authentication, before the app's own rate limits.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class SelfRegistrationLimiter(
    IOptions<AuthorizationServerOptions> options
) : IDisposable
{
    private readonly PartitionedRateLimiter<string> _perIp = PartitionedRateLimiter.Create<string, string>(
        ip => RateLimitPartition.GetFixedWindowLimiter(
            ip,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = options.Value.SelfRegistration.PermitLimit,
                Window = options.Value.SelfRegistration.Window,
                QueueLimit = 0,
            }),
        StringComparer.Ordinal);

    public bool TryAcquire(HttpContext http, out TimeSpan retryAfter)
    {
        using var lease = _perIp.AttemptAcquire(KeyOf(http.Connection.RemoteIpAddress));
        _ = lease.TryGetMetadata(MetadataName.RetryAfter, out retryAfter);
        return lease.IsAcquired;
    }

    public void Dispose() => _perIp.Dispose();

    // One IPv6 connection has a whole /64 to take addresses from, so a /64 counts as one address.
    private static string KeyOf(IPAddress? address)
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
