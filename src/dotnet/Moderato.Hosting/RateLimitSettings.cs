namespace Moderato.Hosting;

/// <summary>How many calls the app takes (<c>Moderato:RateLimits</c>, ADR-0058). The platform admin can change the
/// first two, a tenant can only lower them.</summary>
public sealed class RateLimitSettings
{
    /// <summary>The configuration section.</summary>
    public const string Section = "Moderato:RateLimits";

    /// <summary>Requests per <see cref="Window"/> of one user: apart for the browser session and for each application
    /// that calls as this user. Without sign-in: of one client IP address (IPv6: one /64). Default
    /// 300.</summary>
    public int RequestsPerUser { get; set; } = 300;

    /// <summary>Requests per <see cref="Window"/> of one application (an access token's client), all its users in one
    /// tenant together. Default 3000.</summary>
    public int RequestsPerApplication { get; set; } = 3000;

    /// <summary>Window of the two limits above. Default 1 minute.</summary>
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Requests per <see cref="StrictWindow"/> of one user or IP address (IPv6: one /64) to the endpoints with
    /// <c>ModeratoPolicies.StrictRateLimit</c> (sign-up, uniqueness checks). Default 10.</summary>
    public int StrictRequests { get; set; } = 10;

    /// <summary>Window of <see cref="StrictRequests"/>. Default 1 minute.</summary>
    public TimeSpan StrictWindow { get; set; } = TimeSpan.FromMinutes(1);
}

/// <summary>The permissions to change <see cref="RateLimitSettings"/>.</summary>
public static class RateLimitPermissions
{
    /// <summary>Changes the limits of the platform; only for platform operators.</summary>
    public const string SettingsManagePlatform = "rate-limits.settings.manage-platform";

    /// <summary>Lowers the limits of the own tenant.</summary>
    public const string SettingsManageTenant = "rate-limits.settings.manage-tenant";
}
