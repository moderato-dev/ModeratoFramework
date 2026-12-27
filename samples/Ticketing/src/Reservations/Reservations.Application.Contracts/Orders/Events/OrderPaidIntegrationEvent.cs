using Moderato.Contracts;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.Orders.Events;

/// <summary>
/// <c>reservations.order-paid.v1</c>: the order was paid; its seats are sold. Partition key = order ID.
/// </summary>
/// <param name="OrderId">The order.</param>
/// <param name="PerformanceId">The performance.</param>
/// <param name="PaymentId">The payment, or <see langword="null"/> for a free order.</param>
/// <param name="AmountInCents">The amount paid.</param>
/// <param name="Currency">ISO 4217, <c>EUR</c>.</param>
/// <param name="Seats">The seat labels sold.</param>
/// <param name="PaidAt">When, UTC.</param>
public sealed record OrderPaidIntegrationEvent(
    OrderId OrderId,
    PerformanceId PerformanceId,
    Guid? PaymentId,
    int AmountInCents,
    string Currency,
    IReadOnlyList<string> Seats,
    DateTimeOffset PaidAt
) : IIntegrationEvent<OrderPaidIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "reservations.order-paid.v1";
}
