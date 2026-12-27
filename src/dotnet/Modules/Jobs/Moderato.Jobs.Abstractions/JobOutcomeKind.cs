namespace Moderato.Jobs.Abstractions;

/// <summary>What a <see cref="JobOutcome"/> asks the runtime to do.</summary>
public enum JobOutcomeKind
{
    /// <summary><c>default(JobOutcome)</c>: no outcome; treated as a bug (a failed attempt, retried).</summary>
    None,

    /// <summary>Done.</summary>
    Succeeded,

    /// <summary>
    /// A retryable business outcome (concurrency conflict): a failed attempt, retried after the backoff, dead after the
    /// last attempt.
    /// </summary>
    Retry,

    /// <summary>Can never succeed: dead at once with the error.</summary>
    Rejected,
}
