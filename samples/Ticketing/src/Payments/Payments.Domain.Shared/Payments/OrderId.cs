using Moderato.StronglyTypedValues;

namespace Payments.Domain.Shared.Payments;

/// <summary>The order a payment is for: Reservations' order ID, as Payments knows it (one payment per order).</summary>
/// <param name="Value">The Guid.</param>
[StronglyTypedId(Owner = "reservations")]
public readonly partial record struct OrderId(Guid Value);
