using System.Diagnostics.CodeAnalysis;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.AspNetCore;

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
        using var lease = _perIp.AttemptAcquire(ClientAddress.LimitKeyOf(http.Connection.RemoteIpAddress));
        _ = lease.TryGetMetadata(MetadataName.RetryAfter, out retryAfter);
        return lease.IsAcquired;
    }

    public void Dispose() => _perIp.Dispose();
}
