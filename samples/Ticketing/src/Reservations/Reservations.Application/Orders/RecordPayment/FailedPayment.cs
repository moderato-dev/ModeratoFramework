using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.RecordPayment;

/// <summary>A payment Payments reports as failed (from <c>payments.payment-failed.v1</c>).</summary>
/// <param name="OrderId">The order.</param>
/// <param name="PaymentId">The payment.</param>
/// <param name="Reason">Payments' reason (not interpreted here).</param>
public sealed record FailedPayment(OrderId OrderId, Guid PaymentId, string Reason);
