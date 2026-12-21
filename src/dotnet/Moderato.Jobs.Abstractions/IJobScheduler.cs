namespace Moderato.Jobs.Abstractions;

/// <summary>
/// Schedules background jobs by their arguments; the only job API application code uses. Captures the current tenant,
/// user, culture, trace and audit scope and restores them when the job runs.
/// NOT transactional with the application database: a job that is the consequence of a state change is scheduled by the
/// subscriber of the integration event (outbox → event → subscriber → <see cref="ScheduleAsync{TArgs}"/>), with a
/// <see cref="JobOptions.DeduplicationKey"/> because subscribers can be redelivered.
/// </summary>
public interface IJobScheduler
{
    /// <summary>Runs the job registered for <typeparamref name="TArgs"/> as soon as possible.</summary>
    /// <typeparam name="TArgs">The arguments type; exactly one job is registered for it.</typeparam>
    /// <param name="args">The arguments.</param>
    /// <param name="options">Deduplication; <see cref="JobOptions.Default"/> for none.</param>
    /// <param name="cancellationToken">Cancels scheduling, not the job.</param>
    /// <returns>The job ID; with a deduplication key that is already pending, the ID of that job.</returns>
    /// <exception cref="InvalidOperationException">No job is registered for <typeparamref name="TArgs"/>.</exception>
    Task<string> EnqueueAsync<TArgs>(TArgs args, JobOptions options, CancellationToken cancellationToken)
        where TArgs : notnull;

    /// <summary>
    /// Runs the job registered for <typeparamref name="TArgs"/> at <paramref name="runAt"/> (now, when in the past).
    /// </summary>
    /// <typeparam name="TArgs">The arguments type; exactly one job is registered for it.</typeparam>
    /// <param name="args">The arguments.</param>
    /// <param name="runAt">The earliest time to run.</param>
    /// <param name="options">Deduplication; <see cref="JobOptions.Default"/> for none.</param>
    /// <param name="cancellationToken">Cancels scheduling, not the job.</param>
    /// <returns>The job ID; with a deduplication key that is already pending, the ID of that job (its run time is
    /// kept).</returns>
    /// <exception cref="InvalidOperationException">No job is registered for <typeparamref name="TArgs"/>.</exception>
    Task<string> ScheduleAsync<TArgs>(
        TArgs args,
        DateTimeOffset runAt,
        JobOptions options,
        CancellationToken cancellationToken)
        where TArgs : notnull;

    /// <summary>
    /// Cancels a pending job (scheduled, enqueued or waiting for a retry) before its next attempt starts.
    /// </summary>
    /// <param name="jobId">The ID from <see cref="EnqueueAsync{TArgs}"/> or <see cref="ScheduleAsync{TArgs}"/>.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// <see langword="true"/> when the job will not run again; <see langword="false"/> when it is unknown, running,
    /// finished, or the adapter can no longer cancel it. A running attempt is never interrupted.
    /// </returns>
    Task<bool> CancelAsync(string jobId, CancellationToken cancellationToken);
}
