using Moderato.Ids;

namespace Payments.Domain.Shared.Payments;

/// <summary>A payment's ID: a Guid v7, known before the insert (the PSP's idempotency key and the session's reference).</summary>
/// <param name="Value">The Guid.</param>
[StronglyTypedId]
public readonly partial record struct PaymentId(Guid Value)
{
    /// <summary>A new, time-ordered ID.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>The ID.</returns>
    public static PaymentId New(TimeProvider time) => new(Guid.CreateVersion7((time ?? throw new ArgumentNullException(nameof(time))).GetUtcNow()));
}
