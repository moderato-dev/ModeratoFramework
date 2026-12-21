namespace Moderato.Jobs;

/// <summary>
/// Adapter port: stores recurring jobs and calls <see cref="IJobExecutor.TriggerRecurringAsync"/> once per due
/// occurrence of <see cref="RecurringJobDefinition.Cron"/> in <see cref="RecurringJobDefinition.TimeZoneId"/> (native
/// time-zone cron, or <see cref="RecurringJobDefinition.GetNextOccurrence"/>). After downtime: once, not once per
/// missed occurrence.
/// </summary>
public interface IRecurringJobBackend
{
    /// <summary>
    /// Stores the definition, replacing the one with the same ID. An unchanged schedule keeps its next occurrence
    /// (startup applies every declaration again).
    /// </summary>
    /// <param name="definition">The definition.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes when stored.</returns>
    Task AddOrUpdateAsync(RecurringJobDefinition definition, CancellationToken cancellationToken);

    /// <summary>Removes a recurring job; an unknown ID changes nothing.</summary>
    /// <param name="id">The recurring job ID.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes when removed.</returns>
    Task RemoveAsync(string id, CancellationToken cancellationToken);

    /// <summary>The IDs of the stored recurring jobs; empty for an adapter without storage.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The IDs.</returns>
    Task<IReadOnlyCollection<string>> GetIdsAsync(CancellationToken cancellationToken);
}
