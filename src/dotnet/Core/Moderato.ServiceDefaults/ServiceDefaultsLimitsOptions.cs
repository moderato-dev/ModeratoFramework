using System.ComponentModel.DataAnnotations;

namespace Moderato.ServiceDefaults;

/// <summary>Request limits.</summary>
public sealed class ServiceDefaultsLimitsOptions
{
    /// <summary>Time a request may take unless relaxed per endpoint. Default 30 seconds.</summary>
    [TimeSpanRange("00:00:00.1", "01:00:00")]
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Time for endpoints marked <c>WithLongRequestTimeout()</c> (uploads, exports). Default 5 minutes.
    /// </summary>
    [TimeSpanRange("00:00:01", "04:00:00")]
    public TimeSpan LongRequestTimeout { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Largest request body in bytes unless relaxed per endpoint (<c>WithMaxRequestBodySize</c>). Default 1 MiB.
    /// </summary>
    [Range(1L, long.MaxValue)]
    public long MaxRequestBodySize { get; set; } = 1024 * 1024;

    /// <summary>How long the host waits for requests in flight at shutdown. Default 30 seconds.</summary>
    [TimeSpanRange("00:00:01", "00:10:00")]
    public TimeSpan ShutdownTimeout { get; set; } = TimeSpan.FromSeconds(30);
}
