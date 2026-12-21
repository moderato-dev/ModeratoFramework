
namespace Moderato.ServiceDefaults;

/// <summary>
/// Settings of <c>AddModeratoServiceDefaults</c>, bound from <c>Moderato:ServiceDefaults</c> (configuration overrides
/// code) and validated on start. OpenTelemetry exporters are not here: they follow the standard <c>OTEL_*</c> variables
/// and the Application Insights connection string.
/// </summary>
public sealed class ModeratoServiceDefaultsOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:ServiceDefaults";

    /// <summary>
    /// The OpenTelemetry <c>service.name</c>. Default: <c>OTEL_SERVICE_NAME</c>, else the application name.
    /// </summary>
    public string? ServiceName { get; set; }

    /// <summary>
    /// The app version (ADR-0046): the OpenTelemetry <c>service.version</c> and the
    /// <see cref="ModeratoAppVersion.HeaderName"/> header of every response. Default: the informational version of the
    /// entry assembly (MinVer sets it from the git tag) without build metadata.
    /// </summary>
    public string? ServiceVersion { get; set; }

    /// <summary>Request limits (ADR-0021, api.md).</summary>
    public ServiceDefaultsLimitsOptions Limits { get; } = new();

    /// <summary>Response security headers.</summary>
    public ServiceDefaultsSecurityHeadersOptions SecurityHeaders { get; } = new();

    /// <summary>Cross-origin access. No origins = no CORS.</summary>
    public ServiceDefaultsCorsOptions Cors { get; } = new();

    /// <summary>In-app rate limiting.</summary>
    public ServiceDefaultsRateLimitingOptions RateLimiting { get; } = new();

    /// <summary>Per-request log buffering.</summary>
    public ServiceDefaultsLogBufferingOptions LogBuffering { get; } = new();

}
