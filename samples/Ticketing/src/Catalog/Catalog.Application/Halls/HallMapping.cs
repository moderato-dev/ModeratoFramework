using Catalog.Application.Contracts.Halls;
using Catalog.Domain.Halls;

namespace Catalog.Application.Halls;

/// <summary>Contract ↔ domain shapes of a hall, shared by the hall use cases.</summary>
internal static class HallMapping
{
    public static IReadOnlyList<Zone> ToZones(IReadOnlyList<ZoneLayout> zones) =>
        [.. zones.Select(zone => new Zone(zone.Name, [.. zone.Rows.Select(row => new SeatRow(row.Label, row.Seats))]))];

    public static HallResponse ToResponse(Hall hall) => new()
    {
        HallId = hall.Id,
        Name = hall.Name.Value,
        Capacity = hall.Layout.Capacity,
        Zones = [.. hall.Layout.Zones.Select(zone => new ZoneLayout
        {
            Name = zone.Name,
            Rows = [.. zone.Rows.Select(row => new RowLayout { Label = row.Label, Seats = row.Seats })],
        })],
        Version = hall.Version,
    };
}
