using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Microsoft.Extensions.Time.Testing;
using Moderato.Contracts;
using Moderato.Testing;

namespace Catalog.Domain.Tests.Halls;

public sealed class CreatingAHall
{
    private static readonly FakeTimeProvider Time = new(new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void A_hall_is_created_with_its_name_its_layout_and_the_capacity_of_its_seats()
    {
        var name = HallName.Create("  Main hall ").AssertSuccess();
        var layout = HallLayout.Create(StoredHalls.SmallLayout().Zones).AssertSuccess();

        var hall = Hall.Create(name, layout, Time);

        Assert.Equal(("Main hall", 8, 0L), (hall.Name.Value, hall.Layout.Capacity, hall.Version));
        Assert.Equal(["Stalls", "Balcony"], hall.Layout.ZoneNames);
    }

    [Theory]
    [InlineData(null, HallNameProblem.Empty)]
    [InlineData("   ", HallNameProblem.Empty)]
    [InlineData("x", null)]
    public void A_hall_needs_a_name(string? name, HallNameProblem? problem)
    {
        var result = HallName.Create(name);

        if (problem is null)
            result.AssertSuccess();
        else
            Assert.Equal(problem, result.AssertFailure().Is<HallErrors.InvalidName>().Reason);
    }

    [Fact]
    public void A_hall_name_is_at_most_100_characters()
    {
        HallName.Create(new string('x', StringLengths.Name)).AssertSuccess();

        var error = HallName.Create(
            new string('x', StringLengths.Name + 1)).AssertFailure().Is<HallErrors.InvalidName>();

        Assert.Equal(HallNameProblem.TooLong, error.Reason);
    }

    [Fact]
    public void A_hall_holds_at_most_500_seats()
    {
        HallLayout.Create(StoredHalls.ZonesWithSeats(500)).AssertSuccess();

        var error = HallLayout.Create(
            StoredHalls.ZonesWithSeats(501)).AssertFailure().Is<HallErrors.CapacityExceeded>();

        Assert.Equal((501, 500), (error.Actual, error.Maximum));
    }

    [Fact]
    public void Seat_labels_are_unique_within_the_hall_also_across_zones()
    {
        var error = HallLayout.Create(
        [
            new Zone("Stalls", [new SeatRow("A", ["A1", "A2"])]),
            new Zone("Balcony", [new SeatRow("A", ["A2"])]),
        ]).AssertFailure().Is<HallErrors.InvalidLayout>();

        Assert.Equal((HallLayoutProblem.DuplicateSeatLabel, "A2"), (error.Problem, error.Subject));
    }

    [Fact]
    public void Zone_names_are_unique_within_the_hall()
    {
        var error = HallLayout.Create(
        [
            new Zone("Stalls", [new SeatRow("A", ["A1"])]),
            new Zone("stalls", [new SeatRow("B", ["B1"])]),
        ]).AssertFailure().Is<HallErrors.InvalidLayout>();

        Assert.Equal((HallLayoutProblem.DuplicateZoneName, "stalls"), (error.Problem, error.Subject));
    }

    [Fact]
    public void A_hall_has_seats_and_every_zone_and_every_row_has_at_least_one()
    {
        var noZones = HallLayout.Create([]).AssertFailure().Is<HallErrors.InvalidLayout>();
        var emptyZone = HallLayout.Create([new Zone("Stalls", [])]).AssertFailure().Is<HallErrors.InvalidLayout>();
        var emptyRow = HallLayout.Create(
            [new Zone("Stalls", [new SeatRow("A", [])])]).AssertFailure().Is<HallErrors.InvalidLayout>();

        Assert.Equal(HallLayoutProblem.NoSeats, noZones.Problem);
        Assert.Equal((HallLayoutProblem.EmptyZone, "Stalls"), (emptyZone.Problem, emptyZone.Subject));
        Assert.Equal((HallLayoutProblem.EmptyRow, "A"), (emptyRow.Problem, emptyRow.Subject));
    }

    [Fact]
    public void Zone_row_and_seat_labels_are_not_blank()
    {
        var error = HallLayout.Create(
            [new Zone("Stalls", [new SeatRow("A", ["A1", " "])])]).AssertFailure().Is<HallErrors.InvalidLayout>();

        Assert.Equal(HallLayoutProblem.BlankLabel, error.Problem);
    }
}
