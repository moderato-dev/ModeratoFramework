using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.AspNetCore.Bff;

// Not a rate limiter middleware policy: it must work without UseRateLimiter(), and the user name is known only after
// the form is read.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class LocalSignInRateLimiter(
    IOptions<BffOptions> bff
) : IDisposable
{
    private readonly PartitionedRateLimiter<string> _perUserName = FixedWindow(
        bff.Value.LocalSignInRateLimit.UserNamePermitLimit,
        bff.Value.LocalSignInRateLimit.UserNameWindow);

    private readonly PartitionedRateLimiter<string> _perIp = FixedWindow(
        bff.Value.LocalSignInRateLimit.IpPermitLimit,
        bff.Value.LocalSignInRateLimit.IpWindow);

    public bool TryAcquire(IPAddress? client, string normalizedUserName, out TimeSpan retryAfter)
    {
        var ip = ClientAddress.LimitKeyOf(client);

        // Zero permits only looks: an IP over the wide limit adds no more user names to memory. The attempt counts for
        // the IP last, so one user name refused over and over does not use up the IP of the others.
        return IsAcquired(_perIp, ip, 0, out retryAfter)
            && IsAcquired(_perUserName, $"{ip} {Hash(normalizedUserName)}", 1, out retryAfter)
            && IsAcquired(_perIp, ip, 1, out retryAfter);
    }

    public void Dispose()
    {
        _perUserName.Dispose();
        _perIp.Dispose();
    }

    private static bool IsAcquired(
        PartitionedRateLimiter<string> limiter,
        string key,
        int permits,
        out TimeSpan retryAfter)
    {
        using var lease = limiter.AttemptAcquire(key, permits);
        _ = lease.TryGetMetadata(MetadataName.RetryAfter, out retryAfter);
        return lease.IsAcquired;
    }

    // A fixed-size key, whatever the length of the posted name; no user name stays in memory.
    private static string Hash(string userName) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userName)));

    private static PartitionedRateLimiter<string> FixedWindow(int permits, TimeSpan window) =>
        PartitionedRateLimiter.Create<string, string>(
            key => RateLimitPartition.GetFixedWindowLimiter(
                key,
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0 }),
            StringComparer.Ordinal);
}
