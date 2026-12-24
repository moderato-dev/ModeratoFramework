using Moderato.Testing;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Domain.Tests.Seatings;

public sealed class HoldingSeats
{
    [Fact]
    public void Held_seats_are_the_orders_for_15_minutes_priced_at_the_current_level_per_zone_and_ticket_type()
    {
        var seating = Stored.Seating(level: PriceLevel.High);

        var held = seating.Hold(
            Stored.OrderId,
            [new("A1", TicketType.Adult), new("C2", TicketType.Child)],
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock()).AssertSuccess();

        Assert.Equal((PriceLevel.High, Stored.Now.AddMinutes(15)), (held.PriceLevel, held.HeldUntil));
        Assert.Equal(
            [("A1", "Stalls", 2875), ("C2", "Balcony", 805)],
            held.Lines.Select(line => (line.Seat, line.Zone, line.UnitPriceInCents)));
        var a1 = seating.Seats.Single(seat => seat.Label == "A1");
        Assert.Equal((SeatState.Held, Stored.OrderId, Stored.Now.AddMinutes(15)), (a1.State, a1.OrderId, a1.HeldUntil));
    }

    [Fact]
    public void An_order_holds_at_most_8_seats()
    {
        var seating = Stored.Seating(Stored.HallOf(20));

        var error = seating.Hold(
            Stored.OrderId,
            Stored.Adults([.. Enumerable.Range(1, 9).Select(n => $"S{n}")]),
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock())
            .AssertFailure().Is<SeatingErrors.TooManySeats>();

        Assert.Equal((9, 8), (error.Requested, error.Maximum));
        Assert.Equal(8, seating.Hold(
            Stored.OrderId,
            Stored.Adults([.. Enumerable.Range(1, 8).Select(n => $"S{n}")]),
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock())
            .AssertSuccess().Lines.Count);
    }

    [Fact]
    public void A_seat_held_by_someone_else_or_sold_fails_the_whole_hold_naming_those_seats()
    {
        var seating = Stored.Seating();
        seating.Hold(
            Stored.OtherOrderId,
            Stored.Adults("A2"),
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock()).AssertSuccess();
        seating.Sell(Stored.OtherOrderId, ["A2"], Stored.Clock()).AssertSuccess();
        seating.Hold(
            new OrderId(Guid.NewGuid()),
            Stored.Adults("B1"),
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock()).AssertSuccess();

        var error = seating.Hold(
            Stored.OrderId,
            Stored.Adults("A1", "A2", "B1"),
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock()).AssertFailure().Is<SeatingErrors.SeatsUnavailable>();

        Assert.Equal("A2, B1", error.Seats);
        // all or nothing
        Assert.Equal(SeatState.Free, seating.Seats.Single(seat => seat.Label == "A1").StateAt(Stored.Now));
    }

    [Fact]
    public void A_hold_that_has_lapsed_counts_as_free()
    {
        var clock = Stored.Clock();
        var seating = Stored.Seating();
        seating.Hold(Stored.OtherOrderId, Stored.Adults("A1"), Stored.Prices(), Stored.MaxSeats, clock).AssertSuccess();
        clock.Advance(TimeSpan.FromMinutes(15));

        var held = seating.Hold(
            Stored.OrderId,
            Stored.Adults("A1"),
            Stored.Prices(),
            Stored.MaxSeats,
            clock).AssertSuccess();

        Assert.Equal(Stored.OrderId, seating.Seats.Single(seat => seat.Label == "A1").OrderId);
        Assert.Single(held.Lines);
    }

    [Fact]
    public void A_seat_the_hall_does_not_have_is_named()
    {
        var error = Stored.Seating().Hold(
            Stored.OrderId,
            Stored.Adults("A1", "Z9", "Q1"),
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock()).AssertFailure().Is<SeatingErrors.UnknownSeats>();

        Assert.Equal("Z9, Q1", error.Seats);
    }

    [Fact]
    public void A_seat_asked_for_twice_is_named()
    {
        var error = Stored.Seating().Hold(
            Stored.OrderId,
            Stored.Adults("A1", "A1"),
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock()).AssertFailure().Is<SeatingErrors.DuplicateSeats>();

        Assert.Equal("A1", error.Seats);
    }

    [Theory]
    [InlineData(SalesClosedReason.Cancelled)]
    [InlineData(SalesClosedReason.Completed)]
    public void A_closed_seating_takes_no_holds(SalesClosedReason reason)
    {
        var error = Stored.Seating(closed: reason).Hold(
            Stored.OrderId,
            Stored.Adults("A1"),
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock()).AssertFailure().Is<SeatingErrors.SalesClosed>();

        Assert.Equal(reason, error.Reason);
    }

    [Fact]
    public void Sales_stop_when_the_performance_starts()
    {
        var clock = Stored.Clock();
        var seating = Stored.Seating(startsIn: TimeSpan.FromHours(1));
        clock.Advance(TimeSpan.FromHours(1));

        var error = seating.Hold(
            Stored.OrderId,
            Stored.Adults("A1"),
            Stored.Prices(),
            Stored.MaxSeats,
            clock).AssertFailure().Is<SeatingErrors.SalesClosed>();

        Assert.Equal(SalesClosedReason.Started, error.Reason);
    }

    [Fact]
    public void Occupancy_counts_sold_seats_and_live_holds()
    {
        var clock = Stored.Clock();
        var seating = Stored.Seating(Stored.HallOf(10));
        seating.Hold(
            Stored.OtherOrderId,
            Stored.Adults("S1", "S2"),
            Stored.Prices(),
            Stored.MaxSeats,
            clock).AssertSuccess();
        seating.Sell(Stored.OtherOrderId, ["S1", "S2"], clock).AssertSuccess();
        clock.Advance(TimeSpan.FromMinutes(10));
        seating.Hold(
            Stored.OrderId,
            Stored.Adults("S3", "S4", "S5"),
            Stored.Prices(),
            Stored.MaxSeats,
            clock).AssertSuccess();

        Assert.Equal(0.5m, seating.OccupancyAt(clock.GetUtcNow()));
        Assert.Equal(0.2m, seating.OccupancyAt(clock.GetUtcNow().AddMinutes(15)));
    }
}
