using Moderato.Testing;
using Reservations.Domain.Orders;
using Reservations.Domain.Orders.Events;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Tests.Orders;

public sealed class PlacingAnOrder
{
    [Fact]
    public void Holding_seats_places_a_pending_order_that_fixes_the_prices_and_raises_OrderPlaced_with_hold_end()
    {
        var seating = Stored.Seating(level: PriceLevel.Peak);
        var held = seating.Hold(
            Stored.OrderId,
            Stored.Adults("A1", "A2"),
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock()).AssertSuccess();

        var order = Order.Place(Stored.OrderId, Stored.PerformanceId, "customer-1", held, Stored.Clock());

        Assert.Equal(
            (OrderState.Pending, PriceLevel.Peak, 6500, 6500),
            (order.State, order.PriceLevel, order.SubtotalInCents, order.TotalInCents));
        var placed = order.AssertRaised<OrderPlaced>();
        Assert.Equal(
            (Stored.OrderId, Stored.PerformanceId, Stored.Now.AddMinutes(15)),
            (placed.OrderId, placed.PerformanceId, placed.ExpiresAt));
    }
}
