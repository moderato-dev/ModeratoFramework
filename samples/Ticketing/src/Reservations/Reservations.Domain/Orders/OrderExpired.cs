using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Moderato.Domain;

namespace Reservations.Domain.Orders;

/// <summary>The order's hold lapsed before payment: its seats are released.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="PerformanceId">The performance.</param>
/// <param name="ExpiredAt">When the hold lapsed.</param>
public sealed record OrderExpired(OrderId OrderId, PerformanceId PerformanceId, DateTimeOffset ExpiredAt) : IDomainEvent;
