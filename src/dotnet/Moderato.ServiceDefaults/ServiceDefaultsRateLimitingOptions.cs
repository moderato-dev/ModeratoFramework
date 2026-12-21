using System.ComponentModel.DataAnnotations;

namespace Moderato.ServiceDefaults;

/// <summary>Rate limiting by user (else client IP).</summary>
public sealed class ServiceDefaultsRateLimitingOptions
{
    /// <summary>Switch for hosts behind a gateway that limits already. Default on.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Requests per <see cref="Window"/> for all endpoints. Default 300.</summary>
    [Range(1, 1_000_000)]
    public int PermitLimit { get; set; } = 300;

    /// <summary>
    /// Requests per <see cref="StrictWindow"/> for endpoints with the strict policy (login, uniqueness checks). Default
    /// 10.
    /// </summary>
    [Range(1, 1_000_000)]
    public int StrictPermitLimit { get; set; } = 10;

    /// <summary>Window of <see cref="PermitLimit"/>. Default 1 minute.</summary>
    [TimeSpanRange("00:00:01", "01:00:00")]
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Window of <see cref="StrictPermitLimit"/>. Default 1 minute.</summary>
    [TimeSpanRange("00:00:01", "01:00:00")]
    public TimeSpan StrictWindow { get; set; } = TimeSpan.FromMinutes(1);
}
