using Microsoft.Extensions.Options;
using Moderato.Auditing.Abstractions;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Results;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Application.Seatings;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Application.Orders;

public sealed class PlaceOrderHandler(
    ISeatingRepository seatings,
    IOrderRepository orders,
    CatalogPriceLists priceLists,
    IOptionsSnapshot<OrderSettings> settings,
    ICurrentUser user,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<PlaceOrderRequest, Result<PlaceOrderResponse, PlaceOrderError>>
{
    public async Task<Result<PlaceOrderResponse, PlaceOrderError>> HandleAsync(
        PlaceOrderRequest command,
        CancellationToken cancellationToken)
    {
        var customerId = user.UserId ?? throw new InvalidOperationException("Placing an order needs a signed-in user.");
        var seating = await seatings.GetAsync(command.PerformanceId, cancellationToken);
        if (seating is null)
            return new SeatingErrors.Unknown(command.PerformanceId);

        var priceList = await priceLists.GetAsync(command.PerformanceId, cancellationToken);
        if (priceList is null)
            return new SeatingErrors.Unknown(command.PerformanceId);

        if (priceList.ClosedReason is { } reason)
            return new SeatingErrors.SalesClosed(reason);

        if (!priceList.IsOnSale)
            return new SeatingErrors.Unknown(command.PerformanceId);

        var orderId = OrderId.New(time);
        var held = seating.Hold(
            orderId,
            [.. command.Seats.Select(seat => new SeatRequest(seat.Seat, seat.TicketType))],
            priceList.Prices,
            settings.Value.MaxSeatsPerOrder,
            time);
        if (held.IsFailure)
            return held.Failure;

        var order = Order.Place(orderId, seating.Id, customerId, held.Value, time);
        orders.Add(order);
        using var audit = audits.Begin("audit.orders.placed", ("seats", order.Lines.Count));

        var saved = await seatings.SaveAsync(seating, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return order.ToPlaced();
    }
}
