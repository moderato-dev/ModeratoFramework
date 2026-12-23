using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Tests.Seatings;

public sealed class OpeningASeating
{
    [Fact]
    public void A_performance_on_sale_opens_with_every_seat_free_and_nobody_holding_any()
    {
        var seating = Seating.Open(
            Stored.PerformanceId,
            Stored.Now.AddDays(7),
            Stored.Now.AddDays(7).AddHours(2),
            Stored.SmallHall(),
            Stored.Clock());

        Assert.All(seating.Seats, seat => Assert.Equal(SeatState.Free, seat.StateAt(Stored.Now)));
        Assert.Equal(
            (0m, 8, (SalesClosedReason?)null),
            (seating.OccupancyAt(Stored.Now), seating.Seats.Count, seating.ClosedReason));
    }

    [Theory]
    [InlineData(30, PriceLevel.Low)]
    [InlineData(7, PriceLevel.Normal)]
    public void It_opens_at_the_price_level_of_an_empty_hall(int daysUntilStart, PriceLevel expected)
    {
        var seating = Seating.Open(
            Stored.PerformanceId,
            Stored.Now.AddDays(daysUntilStart),
            Stored.Now.AddDays(daysUntilStart).AddHours(2),
            Stored.SmallHall(),
            Stored.Clock());

        Assert.Equal(expected, seating.PriceLevel);
    }
}
