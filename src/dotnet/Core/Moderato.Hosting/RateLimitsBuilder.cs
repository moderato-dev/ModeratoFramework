using System.Threading.RateLimiting;

namespace Moderato.Hosting;

/// <summary>How the calls of the app are counted; choose one.</summary>
public sealed class RateLimitsBuilder
{
    internal RateLimitsBuilder()
    {
    }

    internal bool IsChosen { get; private set; }

    // Null: no limits here.
    internal Func<IServiceProvider, RateLimitCount, RateLimiter>? Counter { get; private set; }

    /// <summary>Every server counts for itself: with three servers a user gets up to three times the limit.</summary>
    public RateLimitsBuilder CountPerServer() => CountWith((_, count) => new FixedWindowRateLimiter(
        new FixedWindowRateLimiterOptions
        {
            PermitLimit = count.PermitLimit,
            Window = count.Window,
            QueueLimit = 0,
            // The middleware's partitions replenish their limiters themselves.
            AutoReplenishment = false,
        }));

    /// <summary>The app's own counter, e.g. one that all servers share.</summary>
    /// <param name="counter">Makes the limiter of one <see cref="RateLimitCount"/>; it is kept while it is in use. Its
    /// lease gives <see cref="MetadataName.RetryAfter"/>, else the answer has no <c>Retry-After</c>.</param>
    public RateLimitsBuilder CountWith(Func<IServiceProvider, RateLimitCount, RateLimiter> counter)
    {
        ArgumentNullException.ThrowIfNull(counter);
        return Choose(counter);
    }

    /// <summary>No limits here: a gateway in front of the app limits already. That includes the strict ones.</summary>
    public RateLimitsBuilder LeaveToGateway() => Choose(counter: null);

    private RateLimitsBuilder Choose(Func<IServiceProvider, RateLimitCount, RateLimiter>? counter)
    {
        if (IsChosen)
            throw new InvalidOperationException("Choose one way to count the calls.");

        IsChosen = true;
        Counter = counter;
        return this;
    }
}

/// <summary>One thing to count: the calls of one user or application.</summary>
/// <param name="Key">Whose calls; the same on every server. Printable ASCII.</param>
/// <param name="PermitLimit">The calls allowed per <paramref name="Window"/>. Can change for the same key: the new
/// value comes with a new limiter.</param>
/// <param name="Window">The window.</param>
public sealed record RateLimitCount(string Key, int PermitLimit, TimeSpan Window);
