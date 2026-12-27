using Moderato.Contracts;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.Orders.Events;

/// <summary>
/// <c>reservations.order-placed.v1</c>: seats were held for a new order until <paramref name="ExpiresAt"/>; partition
/// key = order ID.
/// </summary>
/// <param name="OrderId">The order.</param>
/// <param name="PerformanceId">The performance (Catalog's performance ID).</param>
/// <param name="ExpiresAt">When the hold lapses, UTC.</param>
public sealed record OrderPlacedIntegrationEvent(
    OrderId OrderId,
    PerformanceId PerformanceId,
    DateTimeOffset ExpiresAt) : IIntegrationEvent<OrderPlacedIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "reservations.order-placed.v1";
}
