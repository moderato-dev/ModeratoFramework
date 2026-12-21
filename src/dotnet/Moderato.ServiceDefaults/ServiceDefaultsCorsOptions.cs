using Microsoft.AspNetCore.Http;

namespace Moderato.ServiceDefaults;

/// <summary>CORS with explicit origins only.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1819:Properties should not return arrays",
    Justification = "Configuration binding replaces arrays; a list would append to the defaults.")]
public sealed class ServiceDefaultsCorsOptions
{
    /// <summary>
    /// Allowed origins (<c>https://app.example.com</c>), per environment. <c>*</c> is refused. Default: none.
    /// </summary>
    public string[] AllowedOrigins { get; set; } = [];

    /// <summary>Request headers a browser may send.</summary>
    public string[] AllowedHeaders { get; set; } =
        [
            "Content-Type",
            "Authorization",
            "Accept-Language",
            "If-Match",
            "If-None-Match",
            "Idempotency-Key",
            "traceparent",
            "tracestate"
        ];

    /// <summary>
    /// Response headers a browser may read; <c>Moderato-Environment</c> is the host's environment
    /// (Moderato.Hosting, ADR-0054).
    /// </summary>
    public string[] ExposedHeaders { get; set; } = [
        "ETag",
        "Location",
        "Retry-After",
        "Idempotent-Replayed",
        ModeratoAppVersion.HeaderName,
        "Moderato-Environment"
    ];

    /// <summary>Methods a browser may use, including <c>QUERY</c>.</summary>
    public string[] AllowedMethods { get; set; } = ["GET", "HEAD", "POST", "PUT", "PATCH", "DELETE", HttpMethods.Query];
}
