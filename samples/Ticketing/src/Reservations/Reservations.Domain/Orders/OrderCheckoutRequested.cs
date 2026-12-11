using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Moderato.Domain;

namespace Reservations.Domain.Orders;

/// <summary>The buyer asked to pay the order's total before <paramref name="ExpiresAt"/>.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="PerformanceId">The performance.</param>
/// <param name="AmountInCents">The total to pay.</param>
/// <param name="Currency">The currency.</param>
/// <param name="Buyer">Who pays.</param>
/// <param name="ExpiresAt">When the hold lapses: a later payment is rejected.</param>
public sealed record OrderCheckoutRequested(
    OrderId OrderId, PerformanceId PerformanceId, int AmountInCents, string Currency, Buyer Buyer, DateTimeOffset ExpiresAt) : IDomainEvent;
