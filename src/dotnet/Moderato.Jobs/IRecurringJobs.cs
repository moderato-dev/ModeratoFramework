using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

/// <summary>
/// Recurring jobs. The framework applies the declarations of every module (<c>AddRecurring</c>) at host start through
/// this port; application code declares, it does not call this at run time.
/// </summary>
public interface IRecurringJobs
{
    /// <summary>
    /// Adds the recurring job, or updates it when <paramref name="id"/> exists. Each occurrence enqueues the job
    /// registered for <typeparamref name="TArgs"/> once (per tenant for <see cref="RecurringScope.PerTenant"/>), unless
    /// the previous one of the same recurring job (and tenant) is still pending: executions never overlap. Missed
    /// occurrences (downtime) run once.
    /// </summary>
    /// <typeparam name="TArgs">The arguments type; exactly one job is registered for it.</typeparam>
    /// <param name="id">The recurring job ID: <c>&lt;module&gt;.&lt;name&gt;</c>
    /// (<c>reservations.recalculate-price-levels</c>).</param>
    /// <param name="args">The arguments of every occurrence.</param>
    /// <param name="schedule">When it runs.</param>
    /// <param name="ianaTimeZone">The IANA time zone the schedule is evaluated in (<c>Europe/Brussels</c>,
    /// <c>Etc/UTC</c>).</param>
    /// <param name="scope">Host or per tenant.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes when the adapter stored the recurring job.</returns>
    Task AddOrUpdateAsync<TArgs>(
        string id,
        TArgs args,
        JobSchedule schedule,
        string ianaTimeZone,
        RecurringScope scope,
        CancellationToken cancellationToken)
        where TArgs : notnull;

    /// <summary>
    /// Removes a recurring job; an unknown ID changes nothing. Pending jobs it already enqueued still run.
    /// </summary>
    /// <param name="id">The recurring job ID.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes when the adapter removed the recurring job.</returns>
    Task RemoveAsync(string id, CancellationToken cancellationToken);
}
