using Moderato.Ids;

namespace Reservations.Domain.Shared.Orders;

/// <summary>An order's ID: a Guid v7, known before the insert (the seats are held for it, and the <c>Location</c> and an idempotent replay need it).</summary>
/// <param name="Value">The Guid.</param>
[StronglyTypedId]
public readonly partial record struct OrderId(Guid Value)
{
    /// <summary>A new, time-ordered ID.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>The ID.</returns>
    public static OrderId New(TimeProvider time) => new(Guid.CreateVersion7((time ?? throw new ArgumentNullException(nameof(time))).GetUtcNow()));
}
