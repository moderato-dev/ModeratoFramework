using System.ComponentModel.DataAnnotations;

namespace Moderato.ServiceDefaults;

/// <summary>Security headers; HSTS is sent for HTTPS requests outside Development.</summary>
public sealed class ServiceDefaultsSecurityHeadersOptions
{
    /// <summary>
    /// CSP of every response that is not an HTML page (API responses). Default <c>default-src 'none'; frame-ancestors
    /// 'none'</c>.
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    public string ContentSecurityPolicy { get; set; } = "default-src 'none'; frame-ancestors 'none'";

    /// <summary>
    /// CSP of HTML pages (<c>Content-Type: text/html</c>), e.g. the index of a single-page app the host serves:
    /// scripts, styles, images, fonts and API calls from the same origin only, no framing, no plugins. Inline styles
    /// are allowed (component libraries set them); inline scripts and <c>eval</c> are not. An API-only host serves no
    /// HTML, so it never sends this policy.
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    public string HtmlContentSecurityPolicy { get; set; } =
        "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src "
        + "'self' data:; connect-src 'self'; "
        + "manifest-src 'self'; form-action 'self'; base-uri 'self'; frame-ancestors 'none'";

    /// <summary><c>Permissions-Policy</c>. Default: every powerful feature off.</summary>
    [Required(AllowEmptyStrings = false)]
    public string PermissionsPolicy { get; set; } = "accelerometer=(), camera=(), geolocation=(), gyroscope=(), "
        + "microphone=(), payment=(), usb=()";

    /// <summary><c>Referrer-Policy</c>. Default <c>no-referrer</c>.</summary>
    [Required(AllowEmptyStrings = false)]
    public string ReferrerPolicy { get; set; } = "no-referrer";

    /// <summary><c>max-age</c> of <c>Strict-Transport-Security</c>. Default 365 days.</summary>
    [TimeSpanRange("00:00:01", "800.00:00:00")]
    public TimeSpan HstsMaxAge { get; set; } = TimeSpan.FromDays(365);
}
