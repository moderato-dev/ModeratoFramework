namespace Moderato.ServiceDefaults;

/// <summary>Names of the policies the host registers, for per-endpoint use.</summary>
public static class ModeratoPolicies
{
    /// <summary>
    /// Request timeout policy for uploads and exports
    /// (<c>.WithRequestTimeout(ModeratoPolicies.LongRequestTimeout)</c>).
    /// </summary>
    public const string LongRequestTimeout = "moderato-long";

    /// <summary>
    /// Rate limit policy of <c>AddModeratoRateLimits</c> (<c>Moderato.Hosting</c>), for sign-up and uniqueness checks
    /// (<c>.RequireRateLimiting(ModeratoPolicies.StrictRateLimit)</c>).
    /// </summary>
    public const string StrictRateLimit = "moderato-strict";

    /// <summary>The CORS policy applied by <c>UseModeratoServiceDefaults</c>.</summary>
    public const string Cors = "moderato-cors";
}
