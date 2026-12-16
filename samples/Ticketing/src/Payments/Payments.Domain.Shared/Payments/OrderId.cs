using Moderato.Ids;

namespace Payments.Domain.Shared.Payments;

/// <summary>The order a payment is for: Reservations' order ID, as Payments knows it (one payment per order).</summary>
/// <param name="Value">The Guid.</param>
// Assigned by another module: this module never calls New. The kind is a placeholder until the owner decides how IDs assigned elsewhere are declared (no New).
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct OrderId(Guid Value);
