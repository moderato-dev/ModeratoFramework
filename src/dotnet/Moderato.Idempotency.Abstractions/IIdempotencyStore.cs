namespace Moderato.Idempotency.Abstractions;

/// <summary>Port: where keys, request hashes and responses live, in the unit of work of the handler's changes. After a
/// claim (<see cref="BeginAsync"/>) a request calls exactly one of <see cref="CompleteAsync"/> (commits) or
/// <see cref="AbandonAsync"/> (drops the claim and the changes).</summary>
public interface IIdempotencyStore
{
    /// <summary>Claims the key when absent or expired: one of concurrent claims wins, the others see
    /// <see cref="IdempotencyClaimStatus.InFlight"/>. Any outcome but <see cref="IdempotencyClaimStatus.Claimed"/>
    /// leaves no unit of work open: nothing else is called then.</summary>
    /// <returns>Claimed, completed (with the response), in flight, or key reused.</returns>
    Task<IdempotencyClaim> BeginAsync(IdempotencyRequest request, CancellationToken cancellationToken);

    /// <summary>Stores the response of the claimed key and commits the unit of work (business change +
    /// record).</summary>
    /// <param name="key">A key this store claimed.</param>
    /// <param name="response">The response to replay.</param>
    /// <param name="cancellationToken">Cancels the commit; the middleware passes none: the handler already ran.</param>
    Task CompleteAsync(IdempotencyKey key, IdempotentResponse response, CancellationToken cancellationToken);

    /// <summary>Drops the claim, so a retry runs the handler again; a transactional store rolls back the unit of
    /// work.</summary>
    /// <param name="key">A key this store claimed.</param>
    /// <param name="cancellationToken">Cancels the rollback.</param>
    /// <returns>A task that completes when dropped.</returns>
    Task AbandonAsync(IdempotencyKey key, CancellationToken cancellationToken);
}
