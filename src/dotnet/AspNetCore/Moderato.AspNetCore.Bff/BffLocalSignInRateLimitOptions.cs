namespace Moderato.AspNetCore.Bff;

/// <summary>
/// The two limits of the local sign-in post, enforced by the endpoint itself: a strict one per client IP and user name,
/// a wide one per client IP over all user names. A refused attempt on one user name does not count for the wide one. An
/// IPv6 /64 network counts as one client IP.
/// </summary>
public sealed class BffLocalSignInRateLimitOptions
{
    /// <summary>Attempts per <see cref="UserNameWindow"/> for one user name from one client IP. Default 10.</summary>
    public int UserNamePermitLimit { get; set; } = 10;

    /// <summary>Window of <see cref="UserNamePermitLimit"/>. Default 1 minute.</summary>
    public TimeSpan UserNameWindow { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Attempts per <see cref="IpWindow"/> from one client IP, whatever the user name (one password tried on many
    /// accounts). Everyone in an office can share one IP: keep it wide. Default 100.
    /// </summary>
    public int IpPermitLimit { get; set; } = 100;

    /// <summary>Window of <see cref="IpPermitLimit"/>. Default 1 minute.</summary>
    public TimeSpan IpWindow { get; set; } = TimeSpan.FromMinutes(1);
}
