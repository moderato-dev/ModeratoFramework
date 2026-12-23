using Moderato.Domain;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Orders.Events;

public sealed record OrderCancelled(
    OrderId OrderId,
    PerformanceId PerformanceId,
    CancellationReason Reason,
    Guid? PaymentId,
    int RefundInCents,
    DateTimeOffset CancelledAt
) : IDomainEvent;
