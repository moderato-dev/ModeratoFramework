using Moderato.Domain;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Orders.Events;

public sealed record OrderCheckoutRequested(
    OrderId OrderId,
    PerformanceId PerformanceId,
    int AmountInCents,
    string Currency,
    Buyer Buyer,
    DateTimeOffset ExpiresAt
) : IDomainEvent;
