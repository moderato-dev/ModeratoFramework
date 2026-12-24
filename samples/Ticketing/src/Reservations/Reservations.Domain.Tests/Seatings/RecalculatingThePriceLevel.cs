using Moderato.Testing;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Tests.Seatings;

public sealed class RecalculatingThePriceLevel
{
    [Fact]
    public void The_level_follows_the_current_occupancy_and_time_until_the_start()
    {
        var seating = Stored.Seating(Stored.HallOf(10), startsIn: TimeSpan.FromDays(7), level: PriceLevel.Normal);
        seating.Hold(
            Stored.OrderId,
            Stored.Adults("S1", "S2", "S3", "S4", "S5", "S6"),
            Stored.Prices(),
            Stored.MaxSeats,
            Stored.Clock()).AssertSuccess();

        Assert.True(seating.RecalculatePriceLevel(Stored.Clock()));
        Assert.False(seating.RecalculatePriceLevel(Stored.Clock()));

        Assert.Equal(PriceLevel.High, seating.PriceLevel);
    }

    [Fact]
    public void A_lapsed_hold_brings_the_level_down_again()
    {
        var clock = Stored.Clock();
        var seating = Stored.Seating(Stored.HallOf(10), level: PriceLevel.High);
        seating.Hold(
            Stored.OrderId,
            Stored.Adults("S1", "S2", "S3", "S4", "S5", "S6"),
            Stored.Prices(),
            Stored.MaxSeats,
            clock).AssertSuccess();
        clock.Advance(TimeSpan.FromMinutes(15));

        seating.RecalculatePriceLevel(clock);

        Assert.Equal(PriceLevel.Normal, seating.PriceLevel);
    }

    [Fact]
    public void A_closed_seating_keeps_its_level()
    {
        var seating = Stored.Seating(
            Stored.HallOf(10),
            startsIn: TimeSpan.FromDays(30),
            level: PriceLevel.Normal,
            closed: SalesClosedReason.Cancelled);

        Assert.False(seating.RecalculatePriceLevel(Stored.Clock()));
        Assert.Equal(PriceLevel.Normal, seating.PriceLevel);
    }
}
