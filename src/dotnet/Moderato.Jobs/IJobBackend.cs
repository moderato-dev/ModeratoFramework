namespace Moderato.Jobs;

/// <summary>
/// Adapter port: stores and runs jobs. Implemented once per adapter (in-memory, Hangfire, …); exactly one adapter per
/// host. The adapter runs a stored job by calling <see cref="IJobExecutor.ExecuteAsync"/> and carries out the returned
/// outcome. Its own automatic retry is disabled: the runtime owns retries.
/// </summary>
public interface IJobBackend
{
    /// <summary>Stores a job to run at <paramref name="runAt"/>, or as soon as possible.</summary>
    /// <param name="envelope">The job.</param>
    /// <param name="runAt">The earliest run time; <see langword="null"/> = now.</param>
    /// <param name="deduplicationKey">
    /// Already scoped by tenant and job name. While a job with this key is pending (scheduled, enqueued, running or
    /// waiting for a retry), store nothing and return that job's ID. Free again once the job succeeded, died or was
    /// cancelled.
    /// </param>
    /// <param name="cancellationToken">Cancels storing.</param>
    /// <returns>The job ID: stable over all attempts.</returns>
    Task<string> EnqueueAsync(
        JobEnvelope envelope,
        DateTimeOffset? runAt,
        string? deduplicationKey,
        CancellationToken cancellationToken);

    /// <summary>Removes a pending job before its next attempt starts; never interrupts a running attempt.</summary>
    /// <param name="jobId">The job ID.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns><see langword="true"/> when the job will not run again; otherwise <see langword="false"/>.</returns>
    Task<bool> CancelAsync(string jobId, CancellationToken cancellationToken);
}
