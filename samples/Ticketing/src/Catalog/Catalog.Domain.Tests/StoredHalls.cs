using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls;

namespace Catalog.Domain.Tests;

internal static class StoredHalls
{
    public static readonly HallId Id = new(Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47"));

    public static HallLayout SmallLayout() => HallLayout.FromStorage(
    [
        new Zone("Stalls", [new SeatRow("A", ["A1", "A2", "A3"]), new SeatRow("B", ["B1", "B2", "B3"])]),
        new Zone("Balcony", [new SeatRow("C", ["C1", "C2"])]),
    ]);

    public static Hall Small() => Hall.FromStorage(Id, HallName.FromStorage("Main hall"), SmallLayout(), version: 3);

    public static IReadOnlyList<Zone> ZonesWithSeats(int seats)
    {
        var rows = Enumerable.Range(0, (seats + 19) / 20)
            .Select(row => new SeatRow($"R{row + 1}",
                [.. Enumerable.Range(1, Math.Min(20, seats - (row * 20))).Select(seat => $"R{row + 1}-{seat}")]))
            .ToList();
        return [new Zone("Stalls", rows)];
    }
}
