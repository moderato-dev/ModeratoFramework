using System.Text.Json;
using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls;

namespace Catalog.Infrastructure.Database.Halls;

/// <summary>Storage row of a hall (<c>catalog.Halls</c>); the layout is a JSON document (read and written whole with the aggregate).</summary>
internal sealed class HallRow
{
    public HallId Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Capacity { get; set; }

    public string Layout { get; set; } = "[]";

    public long Version { get; set; }

    public Hall ToDomain() =>
        Hall.FromStorage(Id, HallName.FromStorage(Name), HallLayout.FromStorage(LayoutJson.Read(Layout)), Version);

    public void ApplyFrom(Hall hall)
    {
        Name = hall.Name.Value;
        Capacity = hall.Layout.Capacity;
        Layout = LayoutJson.Write(hall.Layout.Zones);
    }

    /// <summary>The stored JSON shape of a layout: its own records, so a domain rename does not change stored documents.</summary>
    internal static class LayoutJson
    {
        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

        public static string Write(IReadOnlyList<Zone> zones) => JsonSerializer.Serialize(
            zones.Select(zone => new StoredZone(zone.Name, [.. zone.Rows.Select(row => new StoredRow(row.Label, [.. row.Seats]))])).ToList(),
            Options);

        public static IReadOnlyList<Zone> Read(string json) =>
            [.. (JsonSerializer.Deserialize<List<StoredZone>>(json, Options) ?? [])
                .Select(zone => new Zone(zone.Name, [.. zone.Rows.Select(row => new SeatRow(row.Label, row.Seats))]))];

        private sealed record StoredZone(string Name, List<StoredRow> Rows);

        private sealed record StoredRow(string Label, List<string> Seats);
    }
}
