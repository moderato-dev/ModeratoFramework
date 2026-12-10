namespace Moderato.Jobs.Abstractions;

/// <summary>
/// A background job: one handler per arguments type, registered explicitly per module. Jobs run at least once, so the
/// handler MUST be idempotent: running it twice with the same arguments has the effect of running it once.
/// </summary>
/// <typeparam name="TArgs">
/// The arguments: a small serialisable record with IDs only (load the current state in the job, never pass entities).
/// Stored as JSON while the job is pending: add properties, never rename or remove them while jobs can be pending.
/// </typeparam>
public interface IJob<in TArgs>
    where TArgs : notnull
{
    /// <summary>
    /// Runs the job in a new DI scope, with the tenant, user, culture, trace and audit scope of the code that scheduled it.
    /// Throw to fail the attempt (retried with backoff); throw <see cref="PermanentJobFailureException"/> when retrying cannot help.
    /// </summary>
    /// <param name="args">The arguments.</param>
    /// <param name="context">The job ID, name, attempt and scheduled time.</param>
    /// <param name="cancellationToken">Cancelled when the host shuts down; the attempt is then not counted.</param>
    /// <returns>A task that completes when the job is done.</returns>
    Task ExecuteAsync(TArgs args, JobContext context, CancellationToken cancellationToken);
}
