using Reservations.Domain.Shared.Orders;
using Moderato.Domain;

namespace Reservations.Domain.Orders;

/// <summary>A payment arrived that the order does not accept: Payments refunds it.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="PaymentId">The payment.</param>
/// <param name="AmountInCents">The amount paid.</param>
/// <param name="Reason">Why it was not accepted.</param>
/// <param name="RejectedAt">When.</param>
public sealed record OrderPaymentRejected(OrderId OrderId, Guid PaymentId, int AmountInCents, PaymentRejectionReason Reason, DateTimeOffset RejectedAt)
    : IDomainEvent;
