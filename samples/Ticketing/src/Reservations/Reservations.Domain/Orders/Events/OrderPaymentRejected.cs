using Moderato.Domain;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Orders.Events;

public sealed record OrderPaymentRejected(
    OrderId OrderId,
    Guid PaymentId,
    int AmountInCents,
    PaymentRejectionReason Reason,
    DateTimeOffset RejectedAt)
    : IDomainEvent;
