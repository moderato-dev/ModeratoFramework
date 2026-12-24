using Moderato.Testing;
using Reservations.Domain.Shared.Seatings;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Domain.Tests.Seatings;

public sealed class ReleasingAndSellingSeats
{
    [Fact]
    public void Releasing_an_order_frees_its_held_seats_and_nobody_elses()
    {
        var seating = Stored.Seating();
        seating.Hold(
            Stored.OrderId,
            Stored.Adults("A1", "A2"),
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock()).AssertSuccess();
        seating.Hold(
            Stored.OtherOrderId,
            Stored.Adults("B1"),
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock()).AssertSuccess();

        Assert.True(seating.Release(Stored.OrderId));
        Assert.False(seating.Release(Stored.OrderId));   // idempotent

        Assert.Equal(["B1"], seating.Seats.Where(seat => seat.State != SeatState.Free).Select(seat => seat.Label));
    }

    [Fact]
    public void Selling_a_paid_order_makes_its_seats_sold_even_when_its_hold_lapsed_meanwhile()
    {
        var clock = Stored.Clock();
        var seating = Stored.Seating();
        seating.Hold(
            Stored.OrderId,
            Stored.Adults("A1", "A2"),
            Stored.Prices(),
            Stored.MaxSeats,
            clock).AssertSuccess();
        clock.Advance(TimeSpan.FromMinutes(16));

        seating.Sell(Stored.OrderId, ["A1", "A2"], clock).AssertSuccess();
        seating.Sell(Stored.OrderId, ["A1", "A2"], clock).AssertSuccess();   // idempotent

        Assert.All(
            seating.Seats.Where(seat => seat.Label is "A1" or "A2"),
            seat => Assert.Equal((SeatState.Sold, Stored.OrderId), (seat.State, seat.OrderId)));
    }

    [Fact]
    public void Selling_fails_naming_seats_someone_else_took_after_the_hold_lapsed()
    {
        var clock = Stored.Clock();
        var seating = Stored.Seating();
        seating.Hold(
            Stored.OrderId,
            Stored.Adults("A1", "A2"),
            Stored.Prices(),
            Stored.MaxSeats,
            clock).AssertSuccess();
        clock.Advance(TimeSpan.FromMinutes(16));
        seating.Hold(Stored.OtherOrderId, Stored.Adults("A2"), Stored.Prices(), Stored.MaxSeats, clock).AssertSuccess();

        var error = seating.Sell(
            Stored.OrderId,
            ["A1", "A2"],
            clock).AssertFailure().Is<SeatingErrors.SeatsUnavailable>();

        Assert.Equal("A2", error.Seats);
        Assert.Equal(SeatState.Held, seating.Seats.Single(seat => seat.Label == "A1").State);   // all or nothing
    }

    [Fact]
    public void Closing_keeps_the_first_reason()
    {
        var seating = Stored.Seating();

        Assert.True(seating.Close(SalesClosedReason.Cancelled));
        Assert.False(seating.Close(SalesClosedReason.Completed));

        Assert.Equal(SalesClosedReason.Cancelled, seating.ClosedReason);
    }
}
