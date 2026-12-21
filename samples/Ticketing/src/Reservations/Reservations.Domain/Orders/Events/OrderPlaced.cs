using Moderato.Domain;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Orders.Events;

/// <summary>Seats were held for a new order; its hold lapses at <paramref name="ExpiresAt"/>.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="PerformanceId">The performance.</param>
/// <param name="ExpiresAt">When the hold lapses.</param>
public sealed record OrderPlaced(OrderId OrderId, PerformanceId PerformanceId, DateTimeOffset ExpiresAt) : IDomainEvent;
