namespace Moderato.Idempotency.Abstractions;

/// <summary>
/// Port: where keys, request hashes and responses live. Resolved from the request's scope, so a database store shares
/// the module's DbContext with the handler. Contract (package doc, <c>IdempotencyStoreContract</c>):
/// <see cref="BeginAsync"/> claims the key in the store's unit of work; the handler's changes join that unit of work;
/// <see cref="CompleteAsync"/> stores the response and commits it with them; <see cref="AbandonAsync"/> drops the claim
/// and, for a transactional store, the handler's changes. Each request calls exactly one of complete or abandon after a
/// claim.
/// </summary>
public interface IIdempotencyStore
{
    /// <summary>
    /// Looks up the key (records whose <see cref="IdempotencyRequest.ExpiresAt"/> has passed count as absent) and
    /// claims it when absent. Exactly one of concurrent claims of a key wins; the others see
    /// <see cref="IdempotencyClaimStatus.InFlight"/>. Any outcome but <see cref="IdempotencyClaimStatus.Claimed"/>
    /// leaves no unit of work open: nothing else is called then.
    /// </summary>
    /// <param name="request">The key, request hash and expiry.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>Claimed, completed (with the response), in flight, or key reused.</returns>
    Task<IdempotencyClaim> BeginAsync(IdempotencyRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the response of the claimed key and commits the unit of work (business change + record).
    /// </summary>
    /// <param name="key">A key this store claimed.</param>
    /// <param name="response">The response to replay.</param>
    /// <param name="cancellationToken">Cancels the commit; the middleware passes none: the handler already ran.</param>
    /// <returns>A task that completes when committed.</returns>
    Task CompleteAsync(IdempotencyKey key, IdempotentResponse response, CancellationToken cancellationToken);

    /// <summary>
    /// Drops the claim, so a retry runs the handler again; a transactional store rolls back the unit of work.
    /// </summary>
    /// <param name="key">A key this store claimed.</param>
    /// <param name="cancellationToken">Cancels the rollback.</param>
    /// <returns>A task that completes when dropped.</returns>
    Task AbandonAsync(IdempotencyKey key, CancellationToken cancellationToken);
}
