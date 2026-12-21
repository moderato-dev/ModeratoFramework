namespace Moderato.Messaging;

/// <summary>Capped exponential backoff with jitter that only shortens the delay (never beyond the maximum).</summary>
internal static class RetryBackoff
{
    /// <param name="failedAttempts">Failed attempts including this one (1 after the first failure).</param>
    /// <param name="options">The relay settings.</param>
    /// <param name="random">A value in [0, 1).</param>
    public static TimeSpan Delay(int failedAttempts, OutboxRelayOptions options, double random)
    {
        var exponential = options.RetryBaseDelay.TotalMilliseconds * Math.Pow(
            options.RetryBackoffFactor,
            failedAttempts - 1);
        var capped = Math.Min(exponential, options.RetryMaxDelay.TotalMilliseconds);
        return TimeSpan.FromMilliseconds(capped * (1 - (options.RetryJitterRatio * random)));
    }
}
