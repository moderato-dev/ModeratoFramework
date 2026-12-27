using System.Linq.Expressions;
using Catalog.Application.Contracts.Halls.Responses;
using Catalog.Application.Contracts.Halls;
using Catalog.Domain.Halls;

namespace Catalog.Application.Halls;

public static class HallMappings
{
    public static readonly Expression<Func<Hall, HallListItem>> ToListItem = h => new HallListItem
    {
        HallId = h.Id,
        Name = h.Name.Value,
        Capacity = h.Capacity,
    };

    public static IReadOnlyList<Zone> ToZones(this IReadOnlyList<ZoneLayout> zones) =>
        [.. zones.Select(zone => new Zone(zone.Name, [.. zone.Rows.Select(row => new SeatRow(row.Label, row.Seats))]))];

    public static HallResponse ToResponse(this Hall hall) => new()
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
