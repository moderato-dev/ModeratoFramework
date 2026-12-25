using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace Moderato.Mail;

/// <summary>Keeps sending within the limits of a provider, per tenant and provider (ML-21).</summary>
public interface IMailThrottle
{
    /// <summary>Takes one place in the current minute.</summary>
    /// <param name="tenantId">The tenant; <see langword="null"/> for the host.</param>
    /// <param name="provider">The provider name.</param>
    /// <param name="retryAfter">When it is full: how long until the next minute starts.</param>
    /// <returns><see langword="true"/> when the mail may be sent now.</returns>
    bool TryAcquire(Guid? tenantId, string provider, out TimeSpan retryAfter);
}

internal sealed class MailThrottle(
    IOptions<MailOptions> options,
    TimeProvider time
) : IMailThrottle
{
    private readonly ConcurrentDictionary<(Guid?, string), Window> _windows = new();

    public bool TryAcquire(Guid? tenantId, string provider, out TimeSpan retryAfter)
    {
        retryAfter = TimeSpan.Zero;
        var limit = options.Value.MaxMailsPerMinute;
        if (limit == 0)
            return true;

        var now = time.GetUtcNow();
        var window = _windows.GetOrAdd((tenantId, provider), _ => new Window());
        lock (window)
        {
            if (now - window.Start >= TimeSpan.FromMinutes(1))
            {
                window.Start = now;
                window.Count = 0;
            }

            if (window.Count < limit)
            {
                window.Count++;
                return true;
            }

            retryAfter = window.Start + TimeSpan.FromMinutes(1) - now;
            return false;
        }
    }

    private sealed class Window
    {
        public DateTimeOffset Start { get; set; } = DateTimeOffset.MinValue;

        public int Count { get; set; }
    }
}
