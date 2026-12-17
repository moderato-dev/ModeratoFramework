using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.RecordPayment;

/// <summary>A payment Payments reports as succeeded (from <c>payments.payment-succeeded.v1</c>).</summary>
/// <param name="OrderId">The order paid.</param>
/// <param name="PaymentId">The payment.</param>
/// <param name="AmountInCents">The amount paid, in euro cents.</param>
public sealed record SucceededPayment(OrderId OrderId, Guid PaymentId, int AmountInCents);
