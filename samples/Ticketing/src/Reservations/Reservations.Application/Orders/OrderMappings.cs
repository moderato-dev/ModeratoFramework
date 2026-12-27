using System.Linq.Expressions;
using Moderato.Contracts;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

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

    public static PagedResult<OrderListItem> WithTitles(
        this PagedResult<OrderListItem> page,
        IReadOnlyDictionary<PerformanceId, string> titles) =>
        new(
            [.. page.Items.Select(o => o with { PerformanceTitle = titles.GetValueOrDefault(o.PerformanceId) })],
            page.Page,
            page.PageSize,
            page.TotalItems);

    public static OrderSettingsResponse ToResponse(this SettingState<int> maxSeatsPerOrder) => new()
    {
        MaxSeatsPerOrder = maxSeatsPerOrder.Value,
        HighestMaxSeatsPerOrder = (int?)maxSeatsPerOrder.Limit?.Maximum ?? OrderSettings.HighestMaxSeatsPerOrder,
        MaxSeatsPerOrderOrigin = maxSeatsPerOrder.ToOrigin(),
    };

    public static PlatformOrderSettingsResponse ToPlatformResponse(this SettingState<int> maxSeatsPerOrder) => new()
    {
        MaxSeatsPerOrder = maxSeatsPerOrder.Value,
        MaxSeatsPerOrderOrigin = maxSeatsPerOrder.ToOrigin(),
        HighestMaxSeatsPerOrder =
            maxSeatsPerOrder.Limit?.Maximum is int highest && highest < OrderSettings.HighestMaxSeatsPerOrder
                ? highest
                : null,
        IsLocked = maxSeatsPerOrder.LockedBy == SettingLayer.Platform,
    };

    private static SettingCorrection ToSettingCorrection(this OrderSettingsCorrection correction) => correction switch
    {
        OrderSettingsCorrection.Nearest => SettingCorrection.Nearest,
        OrderSettingsCorrection.Reset => SettingCorrection.Reset,
        _ => throw new ArgumentOutOfRangeException(nameof(correction), correction, message: null),
    };

    public static void Apply(
        this SettingChanges<OrderSettings> change,
        ChangePlatformOrderSettingsRequest request)
    {
        if (request.MaxSeatsPerOrder is { } maximum)
            change.Set(s => s.MaxSeatsPerOrder, maximum);
        else
            change.Reset(s => s.MaxSeatsPerOrder);

        if (request.HighestMaxSeatsPerOrder is { } highest)
            change.Limit(s => s.MaxSeatsPerOrder, SettingLimit.AtMost(highest));
        else
            change.RemoveLimit(s => s.MaxSeatsPerOrder);

        if (request.Correction is { } correction)
            change.Correct(s => s.MaxSeatsPerOrder, correction.ToSettingCorrection());

        if (request.IsLocked)
            change.Lock(s => s.MaxSeatsPerOrder);
        else
            change.Unlock(s => s.MaxSeatsPerOrder);
    }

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
