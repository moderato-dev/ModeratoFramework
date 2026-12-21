using Moderato.Domain;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Orders.Events;

/// <summary>The order was cancelled: its held seats are released; a paid amount is to be refunded.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="PerformanceId">The performance.</param>
/// <param name="Reason">Why.</param>
/// <param name="PaymentId">The payment to refund, when it was paid.</param>
/// <param name="RefundInCents">The amount to refund (0 when unpaid).</param>
/// <param name="CancelledAt">When.</param>
public sealed record OrderCancelled(
    OrderId OrderId,
    PerformanceId PerformanceId,
    CancellationReason Reason,
    Guid? PaymentId,
    int RefundInCents,
    DateTimeOffset CancelledAt) : IDomainEvent;
