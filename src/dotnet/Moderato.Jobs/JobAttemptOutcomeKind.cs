namespace Moderato.Jobs;

/// <summary>What an adapter does after an attempt; see <see cref="JobAttemptOutcome"/>.</summary>
public enum JobAttemptOutcomeKind
{
    /// <summary>Not an outcome (<see langword="default"/>).</summary>
    None,

    /// <summary>Done: remove the job and free its deduplication key.</summary>
    Succeeded,

    /// <summary>Run the same job ID again, attempt + 1, after <see cref="JobAttemptOutcome.RetryAfter"/>.</summary>
    Retry,

    /// <summary>
    /// Never run again: keep it as failed/dead with <see cref="JobAttemptOutcome.Error"/>; free its deduplication key.
    /// </summary>
    Dead,

    /// <summary>
    /// The host is shutting down: run it again later with the same attempt number (the attempt did not count).
    /// </summary>
    Interrupted,

    /// <summary>
    /// The work has to wait (a suspended tenant): run it again after
    /// <see cref="JobAttemptOutcome.RetryAfter"/> with the same attempt number; its deduplication key stays taken.
    /// </summary>
    Postponed,
}
