using System.ComponentModel.DataAnnotations;

namespace Moderato.ServiceDefaults;

/// <summary>Security headers; HSTS is sent for HTTPS requests outside Development.</summary>
public sealed class ServiceDefaultsSecurityHeadersOptions
{
    /// <summary>CSP of an API (no content of its own). Default <c>default-src 'none'; frame-ancestors 'none'</c>.</summary>
    [Required(AllowEmptyStrings = false)]
    public string ContentSecurityPolicy { get; set; } = "default-src 'none'; frame-ancestors 'none'";

    /// <summary><c>Permissions-Policy</c>. Default: every powerful feature off.</summary>
    [Required(AllowEmptyStrings = false)]
    public string PermissionsPolicy { get; set; } = "accelerometer=(), camera=(), geolocation=(), gyroscope=(), microphone=(), payment=(), usb=()";

    /// <summary><c>Referrer-Policy</c>. Default <c>no-referrer</c>.</summary>
    [Required(AllowEmptyStrings = false)]
    public string ReferrerPolicy { get; set; } = "no-referrer";

    /// <summary><c>max-age</c> of <c>Strict-Transport-Security</c>. Default 365 days.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "800.00:00:00")]
    public TimeSpan HstsMaxAge { get; set; } = TimeSpan.FromDays(365);
}
