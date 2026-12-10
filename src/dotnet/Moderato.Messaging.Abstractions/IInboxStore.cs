namespace Moderato.Messaging.Abstractions;

/// <summary>
/// The consumer's idempotency record of one module, registered keyed by module name (scoped). Implemented by
/// <c>Moderato.EntityFrameworkCore.Outbox</c> (row in the module's DbContext, committed by the handler's own <c>SaveChanges</c>)
/// and <c>Moderato.Messaging.InProcess</c> (in memory). Every implementation passes <c>InboxStoreContract</c>.
/// </summary>
public interface IInboxStore
{
    /// <summary>
    /// Starts handling <paramref name="messageId"/> for <paramref name="subscription"/> in the current unit of work.
    /// <see langword="false"/> when it was completed before: a duplicate, skip it. A begun but not completed message
    /// (handler failed, scope disposed) is forgotten.
    /// </summary>
    /// <param name="subscription">The subscription name.</param>
    /// <param name="messageId">The message ID.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns><see langword="true"/> when the message is new for this subscription.</returns>
    Task<bool> TryBeginAsync(string subscription, Guid messageId, CancellationToken cancellationToken);

    /// <summary>
    /// Persists the record after the handler succeeded, if the handler's own save did not already commit it
    /// (a handler without database changes). From then on <see cref="TryBeginAsync"/> returns <see langword="false"/>.
    /// </summary>
    /// <param name="subscription">The subscription name.</param>
    /// <param name="messageId">The message ID.</param>
    /// <param name="cancellationToken">Cancels the update.</param>
    /// <returns>A task that completes when the record is stored.</returns>
    Task CompleteAsync(string subscription, Guid messageId, CancellationToken cancellationToken);
}
