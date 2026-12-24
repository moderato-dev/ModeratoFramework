using System.Globalization;
using Moderato.Results;

namespace Moderato.Jobs;

/// <summary>
/// The result of one attempt, returned by <see cref="IJobExecutor.ExecuteAsync"/>. The runtime owns the retry policy;
/// the adapter carries the outcome out with its own storage and delayed execution, with its native automatic retry
/// disabled.
/// </summary>
[MustUse]
public readonly record struct JobAttemptOutcome
{
    private JobAttemptOutcome(JobAttemptOutcomeKind kind, TimeSpan retryAfter, string? error)
    {
        Kind = kind;
        RetryAfter = retryAfter;
        Error = error;
    }

    /// <summary>The job is done.</summary>
    public static JobAttemptOutcome Succeeded { get; } = new(JobAttemptOutcomeKind.Succeeded, TimeSpan.Zero, null);

    /// <summary>The host shut down during the attempt; it does not count.</summary>
    public static JobAttemptOutcome Interrupted { get; } = new(JobAttemptOutcomeKind.Interrupted, TimeSpan.Zero, null);

    /// <summary>What to do.</summary>
    public JobAttemptOutcomeKind Kind { get; }

    /// <summary>For <see cref="JobAttemptOutcomeKind.Retry"/> and <see cref="JobAttemptOutcomeKind.Postponed"/>: the
    /// delay before the next attempt.</summary>
    public TimeSpan RetryAfter { get; }

    /// <summary>
    /// For <see cref="JobAttemptOutcomeKind.Retry"/> and <see cref="JobAttemptOutcomeKind.Dead"/>: why the attempt
    /// failed.
    /// </summary>
    public string? Error { get; }

    /// <summary>Run again after a delay.</summary>
    /// <param name="after">The delay, from the retry policy.</param>
    /// <param name="error">Why the attempt failed.</param>
    /// <returns>The outcome.</returns>
    public static JobAttemptOutcome Retry(TimeSpan after, string error) =>
        new(JobAttemptOutcomeKind.Retry, after, error);

    /// <summary>The job did not run and waits; the attempt does not count.</summary>
    /// <param name="delay">The delay before it is tried again.</param>
    /// <returns>The outcome.</returns>
    public static JobAttemptOutcome Postponed(TimeSpan delay) => new(JobAttemptOutcomeKind.Postponed, delay, null);

    /// <summary>Never run again.</summary>
    /// <param name="error">Why the job failed.</param>
    /// <returns>The outcome.</returns>
    public static JobAttemptOutcome Dead(string error) => new(JobAttemptOutcomeKind.Dead, TimeSpan.Zero, error);

    /// <summary>The kind, with the delay and the error when present.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => Kind switch
    {
        JobAttemptOutcomeKind.Retry => string.Create(CultureInfo.InvariantCulture, $"Retry({RetryAfter}, {Error})"),
        JobAttemptOutcomeKind.Postponed => string.Create(CultureInfo.InvariantCulture, $"Postponed({RetryAfter})"),
        JobAttemptOutcomeKind.Dead => $"Dead({Error})",
        _ => Kind.ToString(),
    };
}
