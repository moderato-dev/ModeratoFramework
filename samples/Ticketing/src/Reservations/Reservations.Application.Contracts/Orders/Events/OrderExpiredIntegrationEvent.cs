using Moderato.Contracts;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.Orders.Events;

/// <summary>
/// <c>reservations.order-expired.v1</c>: the hold lapsed before payment; the seats are released. Partition key = order
/// ID.
/// </summary>
/// <param name="OrderId">The order.</param>
/// <param name="PerformanceId">The performance.</param>
/// <param name="ExpiredAt">When the hold lapsed, UTC.</param>
public sealed record OrderExpiredIntegrationEvent(
    OrderId OrderId,
    PerformanceId PerformanceId,
    DateTimeOffset ExpiredAt) : IIntegrationEvent<OrderExpiredIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "reservations.order-expired.v1";
}
