namespace Moderato.Jobs;

/// <summary>
/// Runs jobs for an adapter: the only runtime API an adapter calls. Thread-safe singleton; never throws for a failing
/// job (the outcome says what to do).
/// </summary>
public interface IJobExecutor
{
    /// <summary>
    /// Runs one attempt: resolves the job by name, creates a new DI scope, restores the context, reads the arguments,
    /// runs the job inside an activity that continues the captured trace, records metrics and logs, and applies the
    /// retry policy.
    /// </summary>
    /// <param name="envelope">The envelope the adapter stored.</param>
    /// <param name="jobId">The adapter's job ID; the same for every attempt.</param>
    /// <param name="attempt">1 for the first attempt; + 1 after <see cref="JobAttemptOutcomeKind.Retry"/>; unchanged
    /// after <see cref="JobAttemptOutcomeKind.Interrupted"/>.</param>
    /// <param name="cancellationToken">The adapter's shutdown token: when cancelled during the attempt, the outcome is
    /// <see cref="JobAttemptOutcomeKind.Interrupted"/>.</param>
    /// <returns>What the adapter does next.</returns>
    Task<JobAttemptOutcome> ExecuteAsync(
        JobEnvelope envelope,
        string jobId,
        int attempt,
        CancellationToken cancellationToken);

    /// <summary>
    /// Handles one due occurrence of a recurring job: enqueues the job once in host scope, or once per tenant of the
    /// tenant catalog, each with a deduplication key so an occurrence adds nothing while the previous one is still
    /// pending. A failure to enqueue for one tenant is logged and does not stop the others. Call it once per due
    /// occurrence; after downtime only for the latest missed occurrence (misfire: run once).
    /// </summary>
    /// <param name="definition">The definition the adapter stored.</param>
    /// <param name="occurrence">The occurrence that is due (becomes <c>JobContext.ScheduledFor</c>).</param>
    /// <param name="cancellationToken">Cancels enqueueing.</param>
    /// <returns>A task that completes when the jobs are enqueued.</returns>
    Task TriggerRecurringAsync(
        RecurringJobDefinition definition,
        DateTimeOffset occurrence,
        CancellationToken cancellationToken);
}
