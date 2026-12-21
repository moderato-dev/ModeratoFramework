using System.ComponentModel;

namespace Moderato.Jobs.Abstractions;

/// <summary>
/// What every job declares about itself: its name. Implement <see cref="IJob{TArgs}"/>; this base exists because an
/// interface with a static abstract member cannot be a type argument (CS8920), and so <c>AddJob&lt;TJob&gt;()</c> needs
/// only the job type.
/// </summary>
public interface IJob
{
    /// <summary>
    /// <c>&lt;module&gt;.&lt;kebab-case-name&gt;</c> (<c>reservations.expire-hold</c>): stored with every pending job,
    /// so never rename a job while jobs can be pending.
    /// </summary>
    static abstract string Name { get; }

    /// <summary>
    /// Plumbing for <c>AddJob&lt;TJob&gt;()</c>: hands the job and its arguments type to the registration. Implemented
    /// by <see cref="IJob{TArgs}"/>.
    /// </summary>
    /// <typeparam name="TSelf">The job.</typeparam>
    /// <param name="visitor">The registration.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    static abstract void Accept<TSelf>(IJobTypeVisitor visitor)
        where TSelf : class, IJob;
}

/// <summary>
/// A background job: one handler per arguments type, registered explicitly per module
/// (<c>jobs.AddJob&lt;TJob&gt;()</c>). Jobs run at least once, so the handler MUST be idempotent: running it twice with
/// the same arguments has the effect of running it once.
/// </summary>
/// <typeparam name="TArgs">
/// The arguments: a small serialisable record with IDs only (load the current state in the job, never pass entities).
/// Stored as JSON while the job is pending: add properties, never rename or remove them while jobs can be pending.
/// </typeparam>
public interface IJob<in TArgs> : IJob
    where TArgs : notnull
{
    /// <inheritdoc />
    [EditorBrowsable(EditorBrowsableState.Never)]
    static void IJob.Accept<TSelf>(IJobTypeVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit<TSelf, TArgs>();
    }

    /// <summary>
    /// Runs the job in a new DI scope, with the tenant, user, culture, trace and audit scope of the code that scheduled
    /// it. Return <see cref="JobOutcome.Succeeded"/>, or the outcome of a business error
    /// (<see cref="JobOutcome.From{TError}"/>: a concurrency conflict retries, every other kind is dead at once). An
    /// exception is a transient failure: retried with backoff.
    /// </summary>
    /// <param name="args">The arguments.</param>
    /// <param name="context">The job ID, name, attempt and scheduled time.</param>
    /// <param name="cancellationToken">Cancelled when the host shuts down; the attempt is then not counted.</param>
    /// <returns>The outcome; it must not be ignored.</returns>
    Task<JobOutcome> ExecuteAsync(TArgs args, JobContext context, CancellationToken cancellationToken);
}

/// <summary>
/// Receives a job type with its arguments type, without reflection; see <see cref="IJob.Accept{TSelf}"/>. Implemented
/// by the runtime.
/// </summary>
public interface IJobTypeVisitor
{
    /// <summary>Called with the job and its arguments type.</summary>
    /// <typeparam name="TJob">The job; it implements <see cref="IJob{TArgs}"/> for
    /// <typeparamref name="TArgs"/>.</typeparam>
    /// <typeparam name="TArgs">Its arguments.</typeparam>
    void Visit<TJob, TArgs>()
        where TJob : class, IJob
        where TArgs : notnull;
}
