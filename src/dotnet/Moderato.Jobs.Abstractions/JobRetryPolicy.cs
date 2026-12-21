namespace Moderato.Jobs.Abstractions;

/// <summary>
/// How often a failing job is attempted and how long to wait in between: exponential backoff with jitter, capped.
/// One default per host (<see cref="Default"/> unless configured), optionally overridden per job at registration.
/// </summary>
public sealed record JobRetryPolicy
{
    /// <summary>10 attempts; 30 s, doubling, at most 1 h, ±20 % jitter (≈ 3 h from first to last attempt).</summary>
    public static JobRetryPolicy Default { get; } = new();

    /// <summary>One attempt: a failure is dead at once.</summary>
    public static JobRetryPolicy None { get; } = new() { MaxAttempts = 1 };

    /// <summary>Attempts in total, the first included; at least 1.</summary>
    public int MaxAttempts
    {
        get;
        init =>
            field = value >= 1
                ? value
                : throw new ArgumentOutOfRangeException(nameof(MaxAttempts), value, "At least 1.");
    } = 10;

    /// <summary>The delay after the first failed attempt.</summary>
    public TimeSpan InitialDelay
    {
        get;
        init =>
            field = value >= TimeSpan.Zero
                ? value
                : throw new ArgumentOutOfRangeException(nameof(InitialDelay), value, "Not negative.");
    } = TimeSpan.FromSeconds(30);

    /// <summary>Each next delay is the previous one times this factor; at least 1 (1 = constant delay).</summary>
    public double BackoffFactor
    {
        get;
        init =>
            field = value >= 1
                ? value
                : throw new ArgumentOutOfRangeException(nameof(BackoffFactor), value, "At least 1.");
    } = 2;

    /// <summary>The longest delay, jitter included.</summary>
    public TimeSpan MaxDelay
    {
        get;
        init =>
            field = value >= TimeSpan.Zero
                ? value
                : throw new ArgumentOutOfRangeException(nameof(MaxDelay), value, "Not negative.");
    } = TimeSpan.FromHours(1);

    /// <summary>
    /// Spread of a delay as a fraction of it, 0 to 1: 0.2 = up to 20 % shorter or longer, so retries do not stampede.
    /// </summary>
    public double Jitter
    {
        get;
        init =>
            field = value is >= 0 and <= 1
                ? value
                : throw new ArgumentOutOfRangeException(nameof(Jitter), value, "From 0 to 1.");
    } = 0.2;

    /// <summary>
    /// The delay before the next attempt: <c>min(InitialDelay × BackoffFactor^(failedAttempt − 1) × (1 + Jitter × (2 ×
    /// random − 1)), MaxDelay)</c>, rounded to whole seconds.
    /// </summary>
    /// <param name="failedAttempt">The attempt that failed, starting at 1.</param>
    /// <param name="random">A random number from 0 (inclusive) to 1 (exclusive); 0.5 means no jitter.</param>
    /// <returns>The delay.</returns>
    public TimeSpan GetRetryDelay(int failedAttempt, double random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(failedAttempt, 1);
        if (random is < 0 or >= 1 || double.IsNaN(random))
        {
            throw new ArgumentOutOfRangeException(nameof(random), random, "From 0 (inclusive) to 1 (exclusive).");
        }

        var backoff = InitialDelay == TimeSpan.Zero
            ? 0
            : InitialDelay.TotalSeconds * Math.Pow(BackoffFactor, failedAttempt - 1);
        var seconds = Math.Min(backoff * (1 + (Jitter * ((2 * random) - 1))), MaxDelay.TotalSeconds);
        return TimeSpan.FromSeconds(Math.Round(seconds, MidpointRounding.AwayFromZero));
    }
}
