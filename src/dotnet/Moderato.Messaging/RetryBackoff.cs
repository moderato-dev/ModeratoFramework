namespace Moderato.Messaging;

// The jitter only shortens the delay: never beyond the maximum.
internal static class RetryBackoff
{
    public static TimeSpan Delay(int failedAttempts, OutboxRelayOptions options, double random)
    {
        var exponential = options.RetryBaseDelay.TotalMilliseconds * Math.Pow(
            options.RetryBackoffFactor,
            failedAttempts - 1);
        var capped = Math.Min(exponential, options.RetryMaxDelay.TotalMilliseconds);
        return TimeSpan.FromMilliseconds(capped * (1 - (options.RetryJitterRatio * random)));
    }
}
