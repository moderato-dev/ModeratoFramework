using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Results;

namespace Catalog.Domain.Halls;

public sealed class HallLayout
{
    private HallLayout(IReadOnlyList<Zone> zones)
    {
        Zones = zones;
        Seats = [
            .. zones.SelectMany(
                zone => zone.Rows.SelectMany(
                    row => row.Seats.Select(seat => new SeatInZone(zone.Name, row.Label, seat))))
        ];
        ZoneNames = [.. zones.Select(zone => zone.Name)];
    }

    public IReadOnlyList<Zone> Zones { get; }

    public IReadOnlyList<SeatInZone> Seats { get; }

    public IReadOnlyList<string> ZoneNames { get; }

    public int Capacity => Seats.Count;

    public static Result<HallLayout, HallLayoutError> Create(IReadOnlyList<Zone> zones)
    {
        if (zones.Count == 0)
            return (HallLayoutError)Invalid(HallLayoutProblem.NoSeats, string.Empty);

        var trimmed = new List<Zone>(zones.Count);
        var zoneNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seatLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var zone in zones)
        {
            var zoneName = zone.Name?.Trim() ?? string.Empty;
            if (Check(zoneName, HallConstants.ZoneNameMaxLength) is { } zoneProblem)
                return (HallLayoutError)zoneProblem;

            if (!zoneNames.Add(zoneName))
                return (HallLayoutError)Invalid(HallLayoutProblem.DuplicateZoneName, zoneName);

            if (zone.Rows is not { Count: > 0 })
                return (HallLayoutError)Invalid(HallLayoutProblem.EmptyZone, zoneName);

            var rows = new List<SeatRow>(zone.Rows.Count);
            foreach (var row in zone.Rows)
            {
                var rowLabel = row.Label?.Trim() ?? string.Empty;
                if (Check(rowLabel, HallConstants.LabelMaxLength) is { } rowProblem)
                    return (HallLayoutError)rowProblem;

                if (row.Seats is not { Count: > 0 })
                    return (HallLayoutError)Invalid(HallLayoutProblem.EmptyRow, rowLabel);

                var seats = new List<string>(row.Seats.Count);
                foreach (var seat in row.Seats)
                {
                    var seatLabel = seat?.Trim() ?? string.Empty;
                    if (Check(seatLabel, HallConstants.LabelMaxLength) is { } seatProblem)
                        return (HallLayoutError)seatProblem;

                    if (!seatLabels.Add(seatLabel))
                        return (HallLayoutError)Invalid(HallLayoutProblem.DuplicateSeatLabel, seatLabel);

                    seats.Add(seatLabel);
                }

                rows.Add(new SeatRow(rowLabel, seats));
            }

            trimmed.Add(new Zone(zoneName, rows));
        }

        if (seatLabels.Count > HallConstants.MaxCapacity)
            return (HallLayoutError)new HallErrors.CapacityExceeded(seatLabels.Count, HallConstants.MaxCapacity);

        return new HallLayout(trimmed);
    }

    public static HallLayout FromStorage(IReadOnlyList<Zone> zones) => new(zones);

    public static HallLayout FromSeats(IEnumerable<SeatInZone> seats)
    {
        var zones = new List<(string Name, List<(string Label, List<string> Seats)> Rows)>();
        foreach (var seat in seats)
        {
            if (zones.Count == 0 || zones[^1].Name != seat.ZoneName)
                zones.Add((seat.ZoneName, []));
            var rows = zones[^1].Rows;
            if (rows.Count == 0 || rows[^1].Label != seat.RowLabel)
                rows.Add((seat.RowLabel, []));
            rows[^1].Seats.Add(seat.SeatLabel);
        }

        return new(
            [
                .. zones.Select(
                    zone => new Zone(zone.Name, [.. zone.Rows.Select(row => new SeatRow(row.Label, row.Seats))]))
            ]);
    }

    public bool HasZone(string zoneName) => ZoneNames.Contains(zoneName, StringComparer.Ordinal);

    private static HallErrors.InvalidLayout? Check(string label, int maxLength) =>
        label.Length == 0 ? Invalid(HallLayoutProblem.BlankLabel, label)
        : label.Length > maxLength ? Invalid(HallLayoutProblem.LabelTooLong, label)
        : null;

    private static HallErrors.InvalidLayout Invalid(HallLayoutProblem problem, string subject) => new(problem, subject);
}
