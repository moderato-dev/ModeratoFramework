using System.Globalization;
using Moderato.Results;

namespace Moderato.Jobs;

/// <summary>
/// The result of one attempt, returned by <see cref="IJobExecutor.ExecuteAsync"/>. The runtime owns the retry policy; the
/// adapter carries the outcome out with its own storage and delayed execution, with its native automatic retry disabled.
/// </summary>
[MustUse]
public readonly record struct JobOutcome
{
    private JobOutcome(JobOutcomeKind kind, TimeSpan retryAfter, string? error)
    {
        Kind = kind;
        RetryAfter = retryAfter;
        Error = error;
    }

    /// <summary>The job is done.</summary>
    public static JobOutcome Succeeded { get; } = new(JobOutcomeKind.Succeeded, TimeSpan.Zero, null);

    /// <summary>The host shut down during the attempt; it does not count.</summary>
    public static JobOutcome Interrupted { get; } = new(JobOutcomeKind.Interrupted, TimeSpan.Zero, null);

    /// <summary>What to do.</summary>
    public JobOutcomeKind Kind { get; }

    /// <summary>For <see cref="JobOutcomeKind.Retry"/>: the delay before the next attempt.</summary>
    public TimeSpan RetryAfter { get; }

    /// <summary>For <see cref="JobOutcomeKind.Retry"/> and <see cref="JobOutcomeKind.Dead"/>: why the attempt failed.</summary>
    public string? Error { get; }

    /// <summary>Run again after a delay.</summary>
    /// <param name="after">The delay, from the retry policy.</param>
    /// <param name="error">Why the attempt failed.</param>
    /// <returns>The outcome.</returns>
    public static JobOutcome Retry(TimeSpan after, string error) => new(JobOutcomeKind.Retry, after, error);

    /// <summary>Never run again.</summary>
    /// <param name="error">Why the job failed.</param>
    /// <returns>The outcome.</returns>
    public static JobOutcome Dead(string error) => new(JobOutcomeKind.Dead, TimeSpan.Zero, error);

    /// <summary>The kind, with the delay and the error when present.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => Kind switch
    {
        JobOutcomeKind.Retry => string.Create(CultureInfo.InvariantCulture, $"Retry({RetryAfter}, {Error})"),
        JobOutcomeKind.Dead => $"Dead({Error})",
        _ => Kind.ToString(),
    };
}
