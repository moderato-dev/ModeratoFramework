using Moderato.Domain;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Orders.Events;

public sealed record OrderPaid(
    OrderId OrderId,
    PerformanceId PerformanceId,
    Guid PaymentId,
    int AmountInCents,
    string Currency,
    IReadOnlyList<string> Seats,
    DateTimeOffset PaidAt)
    : IDomainEvent;
