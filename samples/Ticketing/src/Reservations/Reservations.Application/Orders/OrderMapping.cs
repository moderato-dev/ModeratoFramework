using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders;

/// <summary>Order → contract.</summary>
public static class OrderMapping
{
    /// <summary>The order as the API shows it.</summary>
    /// <param name="order">The order.</param>
    /// <returns>The response.</returns>
    public static OrderResponse ToResponse(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);
        var discount = order.Discount;
        return new OrderResponse
        {
            OrderId = order.Id,
            PerformanceId = order.PerformanceId,
            State = order.State,
            PriceLevel = order.PriceLevel,
            Lines = [.. order.Lines.Select(line => new OrderLineResponse
            {
                Seat = line.Seat, Row = line.Row, Zone = line.Zone, TicketType = line.TicketType, UnitPriceInCents = line.UnitPriceInCents,
            })],
            SubtotalInCents = order.SubtotalInCents,
            Discount = discount is null ? null : new OrderDiscountResponse
            {
                Kind = discount.Kind,
                Code = discount.Kind == DiscountKind.Code ? order.DiscountCode?.Code : null,
                Percentage = discount.Percentage,
                AmountInCents = discount.AmountInCents,
            },
            TotalInCents = order.TotalInCents,
            Currency = OrderConstants.Currency,
            PlacedAt = order.PlacedAt,
            ExpiresAt = order.ExpiresAt,
            PaidAt = order.PaidAt,
            CancellationReason = order.CancellationReason,
            Version = order.Version,
        };
    }
}
