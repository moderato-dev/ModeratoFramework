namespace Moderato.Jobs;

/// <summary>What an adapter does after an attempt; see <see cref="JobOutcome"/>.</summary>
public enum JobOutcomeKind
{
    /// <summary>Not an outcome (<see langword="default"/>).</summary>
    None,

    /// <summary>Done: remove the job and free its deduplication key.</summary>
    Succeeded,

    /// <summary>Run the same job ID again, attempt + 1, after <see cref="JobOutcome.RetryAfter"/>.</summary>
    Retry,

    /// <summary>Never run again: keep it as failed/dead with <see cref="JobOutcome.Error"/>; free its deduplication key.</summary>
    Dead,

    /// <summary>The host is shutting down: run it again later with the same attempt number (the attempt did not count).</summary>
    Interrupted,
}
