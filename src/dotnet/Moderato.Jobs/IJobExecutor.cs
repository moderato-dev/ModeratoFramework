namespace Moderato.Jobs;

/// <summary>
/// Runs jobs for an adapter: the only runtime API an adapter calls. Thread-safe singleton; never throws for a failing
/// job (the outcome says what to do).
/// </summary>
public interface IJobExecutor
{
    /// <summary>Runs one attempt in a new DI scope with the captured context, and applies the retry policy.
    /// <paramref name="attempt"/> starts at 1: one more after <see cref="JobAttemptOutcomeKind.Retry"/>, unchanged
    /// after <see cref="JobAttemptOutcomeKind.Interrupted"/>.</summary>
    /// <returns>What the adapter does next.</returns>
    Task<JobAttemptOutcome> ExecuteAsync(
        JobEnvelope envelope,
        string jobId,
        int attempt,
        CancellationToken cancellationToken);

    /// <summary>Enqueues one due occurrence of a recurring job, in host scope or once per tenant, unless the previous
    /// one is still pending. Call it once per due occurrence; after downtime only for the latest missed one.</summary>
    /// <param name="definition">The definition the adapter stored.</param>
    /// <param name="occurrence">The occurrence that is due (becomes <c>JobContext.ScheduledFor</c>).</param>
    /// <param name="cancellationToken">Cancels enqueueing.</param>
    Task TriggerRecurringAsync(
        RecurringJobDefinition definition,
        DateTimeOffset occurrence,
        CancellationToken cancellationToken);
}
