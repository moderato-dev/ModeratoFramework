using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

/// <summary>
/// Recurring jobs. The framework applies the declarations of every module (<c>AddRecurring</c>) at host start through
/// this port; application code declares, it does not call this at run time.
/// </summary>
public interface IRecurringJobs
{
    /// <summary>Adds the recurring job, or updates it when <paramref name="id"/> exists. Each occurrence enqueues the
    /// job of <typeparamref name="TArgs"/> once (per tenant for <see cref="RecurringScope.PerTenant"/>), unless the
    /// previous one is still pending. Missed occurrences run once.</summary>
    Task AddOrUpdateAsync<TArgs>(
        string id,
        TArgs args,
        JobSchedule schedule,
        string ianaTimeZone,
        RecurringScope scope,
        CancellationToken cancellationToken)
        where TArgs : notnull;

    /// <summary>Removes a recurring job; an unknown ID changes nothing. Pending jobs it already enqueued still
    /// run.</summary>
    /// <param name="id">The recurring job ID.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes when the adapter removed the recurring job.</returns>
    Task RemoveAsync(string id, CancellationToken cancellationToken);
}
