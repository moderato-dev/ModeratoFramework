using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Logging;

namespace Moderato.ServiceDefaults;

/// <summary>
/// Per-request log buffering: low-level logs are kept per request and written only when the request fails.
/// </summary>
public sealed class ServiceDefaultsLogBufferingOptions
{
    /// <summary>Default on.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Logs at this level and below are buffered. Default <see cref="LogLevel.Debug"/> (Trace and Debug).
    /// </summary>
    public LogLevel BufferedLevel { get; set; } = LogLevel.Debug;

    /// <summary>
    /// Requests with this status code or higher flush their buffer. Default 400 (4xx are recorded too; 500 always
    /// flushes).
    /// </summary>
    [Range(400, 599)]
    public int FlushFromStatusCode { get; set; } = 400;

    /// <summary>Size of one request's buffer; the oldest records go first. Default 1 MiB.</summary>
    [Range(1024, 100_000_000)]
    public int MaxBufferSizeInBytes { get; set; } = 1024 * 1024;
}
