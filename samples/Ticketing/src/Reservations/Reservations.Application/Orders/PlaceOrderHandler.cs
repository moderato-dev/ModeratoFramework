using Moderato.Context;
using Moderato.Results;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Seatings;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Application.Orders;

/// <summary>
/// PlaceOrder: hold the seats on the performance's seating (the contended aggregate: a concurrent hold is a 409), then
/// create the order for them. Two aggregates by design: the order is new (it cannot conflict), the seating is saved
/// first, both in the request's idempotency transaction; and should the order be lost anyway, its hold lapses by itself
/// after 15 minutes. The base prices come from Catalog (which must have the performance on sale) at the seating's
/// current price level.
/// </summary>
/// <param name="seatings">The seatings.</param>
/// <param name="orders">The orders.</param>
/// <param name="priceLists">Catalog's price lists.</param>
/// <param name="user">The signed-in customer.</param>
/// <param name="time">The clock.</param>
public sealed class PlaceOrderHandler(
    ISeatingRepository seatings,
    IOrderRepository orders,
    CatalogPriceLists priceLists,
    ICurrentUser user,
    TimeProvider time
)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The new order, or why the seats were not held.</returns>
    public async Task<Result<PlaceOrderResponse, PlaceOrderError>> HandleAsync(
        PlaceOrderRequest request,
        CancellationToken cancellationToken)
    {
        var customerId = user.UserId ?? throw new InvalidOperationException("Placing an order needs a signed-in user.");
        var seating = await seatings.GetAsync(request.PerformanceId, cancellationToken);
        if (seating is null)
            return (PlaceOrderError)new SeatingErrors.Unknown(request.PerformanceId);

        var priceList = await priceLists.GetAsync(request.PerformanceId, cancellationToken);
        if (priceList is null)
            return (PlaceOrderError)new SeatingErrors.Unknown(request.PerformanceId);

        if (priceList.ClosedReason is { } reason)
            return (PlaceOrderError)new SeatingErrors.SalesClosed(reason);

        if (!priceList.IsOnSale)
            return (PlaceOrderError)new SeatingErrors.Unknown(request.PerformanceId);

        var orderId = OrderId.New(time);
        var held = seating.Hold(
            orderId,
            [.. request.Seats.Select(seat => new SeatRequest(seat.Seat, seat.TicketType))],
            priceList.Prices,
            time);
        if (held.IsFailure)
            return (PlaceOrderError)held.Error;

        var savedSeating = await seatings.SaveAsync(seating, cancellationToken);
        if (savedSeating.IsFailure)
            return (PlaceOrderError)savedSeating.Error;

        var order = Order.Place(orderId, seating.Id, customerId, held.Value, time);
        var savedOrder = await orders.SaveAsync(order, cancellationToken);
        return savedOrder.IsFailure
            ? throw new InvalidOperationException("A new order cannot conflict: its ID is new.")
            : new PlaceOrderResponse {
                OrderId = order.Id,
                TotalInCents = order.TotalInCents,
                ExpiresAt = order.ExpiresAt
            };
    }
}
