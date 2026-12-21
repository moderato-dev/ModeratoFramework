using Moderato.Domain;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Orders.Events;

public sealed record OrderExpired(
    OrderId OrderId,
    PerformanceId PerformanceId,
    DateTimeOffset ExpiredAt) : IDomainEvent;
