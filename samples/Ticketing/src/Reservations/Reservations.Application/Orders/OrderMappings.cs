using System.Linq.Expressions;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders;

public static class OrderMappings
{
    public static readonly Expression<Func<Order, OrderListItem>> ToListItem = o => new OrderListItem
    {
        OrderId = o.Id,
        PerformanceId = o.PerformanceId,
        CustomerId = o.CustomerId,
        State = o.State,
        Tickets = o.TicketCount,
        TotalInCents = o.TotalInCents,
        PlacedAt = o.PlacedAt,
        ExpiresAt = o.ExpiresAt,
    };

    public static readonly Expression<Func<Order, DiscountCodeRedemption>> ToRedemption =
        o => new DiscountCodeRedemption
        {
            OrderId = o.Id,
            PaidAt = o.PaidAt,
            TotalInCents = o.TotalInCents,
        };

    public static OrderSettingsResponse ToResponse(this OrderSettings settings) => new()
    {
        MaxSeatsPerOrder = settings.MaxSeatsPerOrder,
    };

    public static OrderResponse ToResponse(this Order order) => new()
    {
        OrderId = order.Id,
        PerformanceId = order.PerformanceId,
        State = order.State,
        PriceLevel = order.PriceLevel,
        Lines = [.. order.Lines.Select(line => line.ToResponse())],
        SubtotalInCents = order.SubtotalInCents,
        Discount = order.Discount?.ToResponse(order.DiscountCode),
        TotalInCents = order.TotalInCents,
        Currency = OrderConstants.Currency,
        PlacedAt = order.PlacedAt,
        ExpiresAt = order.ExpiresAt,
        PaidAt = order.PaidAt,
        CancellationReason = order.CancellationReason,
        Version = order.Version,
    };

    public static PlaceOrderResponse ToPlaced(this Order order) => new()
    {
        OrderId = order.Id,
        TotalInCents = order.TotalInCents,
        ExpiresAt = order.ExpiresAt,
    };

    public static PayableOrder ToPayable(this Order order) => new(
        order.Id,
        order.TotalInCents,
        OrderConstants.Currency,
        order.State,
        order.ExpiresAt,
        order.CustomerId);

    public static OrderLineResponse ToResponse(this OrderLine line) => new()
    {
        Seat = line.Seat,
        Row = line.Row,
        Zone = line.Zone,
        TicketType = line.TicketType,
        UnitPriceInCents = line.UnitPriceInCents,
    };

    public static OrderDiscountResponse ToResponse(this OrderDiscount discount, AppliedDiscountCode? code) => new()
    {
        Kind = discount.Kind,
        Code = discount.Kind == DiscountKind.Code ? code?.Code : null,
        Percentage = discount.Percentage,
        AmountInCents = discount.AmountInCents,
    };
}
