using Moderato.Contracts;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.Orders.Events;

/// <summary>
/// <c>reservations.order-cancelled.v1</c>: the order was cancelled and its held seats released. When it was paid
/// (<paramref name="PaymentId"/> set, only for <see cref="CancellationReason.PerformanceCancelled"/>) Payments refunds
/// <paramref name="RefundInCents"/>. Partition key = order ID.
/// </summary>
/// <param name="OrderId">The order.</param>
/// <param name="PerformanceId">The performance.</param>
/// <param name="Reason">Why.</param>
/// <param name="PaymentId">The payment to refund, or <see langword="null"/> when unpaid.</param>
/// <param name="RefundInCents">The amount to refund (0 when unpaid).</param>
/// <param name="Currency">ISO 4217, <c>EUR</c>.</param>
/// <param name="CancelledAt">When, UTC.</param>
public sealed record OrderCancelledIntegrationEvent(
    OrderId OrderId,
    PerformanceId PerformanceId,
    CancellationReason Reason,
    Guid? PaymentId,
    int RefundInCents,
    string Currency,
    DateTimeOffset CancelledAt
) : IIntegrationEvent<OrderCancelledIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "reservations.order-cancelled.v1";
}
