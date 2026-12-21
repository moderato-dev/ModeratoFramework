namespace Moderato.Messaging;

/// <summary>
/// Storage of one module's outbox, registered keyed by module name. Implemented by
/// <c>Moderato.EntityFrameworkCore.Outbox</c>
/// (durable, in the module's DbContext) and <c>Moderato.Messaging.InProcess</c> (in memory, tests only). Every
/// implementation passes <c>OutboxStoreContract</c>. Time comes from <see cref="TimeProvider"/>.
/// </summary>
public interface IOutboxStore
{
    /// <summary>
    /// Stages a message in the caller's unit of work; it becomes visible to <see cref="LeaseBatchAsync"/> when the
    /// caller commits. After the commit, call <see cref="IOutboxSignal.Notify"/> so the relay does not wait for its
    /// next poll.
    /// </summary>
    /// <param name="envelope">The message.</param>
    void Append(MessageEnvelope envelope);

    /// <summary>
    /// Leases up to <paramref name="maxCount"/> pending messages, oldest <see cref="MessageEnvelope.OccurredAt"/> first
    /// (append order on ties): not sent, not dead-lettered, retry time reached, not leased by anyone else. A leased
    /// message is invisible to other relays until <paramref name="leaseDuration"/> has passed; then another relay may
    /// take it over.
    /// </summary>
    /// <param name="maxCount">The batch size.</param>
    /// <param name="leaseDuration">How long the lease holds.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The leased messages; empty when there is nothing to do.</returns>
    Task<IReadOnlyList<OutboxMessage>> LeaseBatchAsync(
        int maxCount,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken);

    /// <summary>
    /// Marks messages as sent (never leased again). Only after the transport confirmed them. Marking twice changes
    /// nothing.
    /// </summary>
    /// <param name="messageIds">The sent messages.</param>
    /// <param name="cancellationToken">Cancels the update.</param>
    /// <returns>A task that completes when the update is stored.</returns>
    Task MarkSentAsync(IReadOnlyCollection<Guid> messageIds, CancellationToken cancellationToken);

    /// <summary>
    /// Records a failed attempt: increments <see cref="OutboxMessage.FailedAttempts"/>, stores
    /// <paramref name="lastError"/>, releases the lease. With <paramref name="retryAt"/> the message is leased again
    /// from then on; <see langword="null"/> dead-letters it (never leased again). A message that is already sent stays
    /// sent.
    /// </summary>
    /// <param name="messageId">The message.</param>
    /// <param name="lastError">The last error; no personal data.</param>
    /// <param name="retryAt">When to try again; <see langword="null"/> = dead letter.</param>
    /// <param name="cancellationToken">Cancels the update.</param>
    /// <returns>A task that completes when the update is stored.</returns>
    Task MarkFailedAsync(
        Guid messageId,
        string lastError,
        DateTimeOffset? retryAt,
        CancellationToken cancellationToken);

    /// <summary>The size of the outbox, for the backlog metrics and alert.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>Pending (not sent, not dead-lettered) and dead-lettered counts, and the oldest pending message's
    /// time.</returns>
    Task<OutboxBacklog> GetBacklogAsync(CancellationToken cancellationToken);
}
