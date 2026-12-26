namespace Moderato.Idempotency.Abstractions;

/// <summary>What <see cref="IIdempotencyStore.BeginAsync"/> found for a key.</summary>
public enum IdempotencyClaimStatus
{
    /// <summary>New (or expired, or abandoned): this request owns the key now; the handler runs.</summary>
    Claimed,

    /// <summary>
    /// Completed with the same request hash: <see cref="IdempotencyClaim.Response"/> is replayed (no handler).
    /// </summary>
    Completed,

    /// <summary>Another unit of work holds the claim and has not completed: 409 with <c>Retry-After</c>.</summary>
    InFlight,

    /// <summary>Completed with another request hash: 422.</summary>
    KeyReused,
}

/// <summary>The outcome of <see cref="IIdempotencyStore.BeginAsync"/>.</summary>
public sealed record IdempotencyClaim
{
    private IdempotencyClaim(IdempotencyClaimStatus status, IdempotentResponse? response)
    {
        Status = status;
        Response = response;
    }

    /// <summary>This request owns the key.</summary>
    public static IdempotencyClaim Claimed { get; } = new(IdempotencyClaimStatus.Claimed, null);

    /// <summary>Another unit of work holds the key.</summary>
    public static IdempotencyClaim InFlight { get; } = new(IdempotencyClaimStatus.InFlight, null);

    /// <summary>The key was completed for another request.</summary>
    public static IdempotencyClaim KeyReused { get; } = new(IdempotencyClaimStatus.KeyReused, null);

    /// <summary>What was found.</summary>
    public IdempotencyClaimStatus Status { get; }

    /// <summary>
    /// The stored response; only when <see cref="Status"/> is <see cref="IdempotencyClaimStatus.Completed"/>.
    /// </summary>
    public IdempotentResponse? Response { get; }

    /// <summary>The key was completed for the same request: replay <paramref name="response"/>.</summary>
    /// <param name="response">The stored response.</param>
    /// <returns>The claim.</returns>
    public static IdempotencyClaim Completed(IdempotentResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new(IdempotencyClaimStatus.Completed, response);
    }
}
