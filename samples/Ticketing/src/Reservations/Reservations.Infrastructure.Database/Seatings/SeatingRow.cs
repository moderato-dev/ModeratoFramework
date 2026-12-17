using System.Text.Json;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Infrastructure.Database.Seatings;

/// <summary>Storage row of a seating (<c>reservations.Seatings</c>); the seats are a JSON document (always loaded and saved whole).</summary>
internal sealed class SeatingRow
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public PerformanceId Id { get; set; }

    public DateTimeOffset StartsAt { get; set; }

    public DateTimeOffset EndsAt { get; set; }

    public PriceLevel PriceLevel { get; set; }

    public SalesClosedReason? ClosedReason { get; set; }

    public int SeatCount { get; set; }

    public string Seats { get; set; } = "[]";

    public long Version { get; set; }

    public Seating ToDomain() => Seating.FromStorage(
        Id, StartsAt, EndsAt,
        (JsonSerializer.Deserialize<List<StoredSeat>>(Seats, Options) ?? [])
            .Select(seat => new Seat(seat.Label, seat.Row, seat.Zone, seat.State, seat.OrderId is { } orderId ? new OrderId(orderId) : null, seat.HeldUntil)),
        PriceLevel, ClosedReason, Version);

    public void ApplyFrom(Seating seating)
    {
        StartsAt = seating.StartsAt;
        EndsAt = seating.EndsAt;
        PriceLevel = seating.PriceLevel;
        ClosedReason = seating.ClosedReason;
        SeatCount = seating.Seats.Count;
        Seats = JsonSerializer.Serialize(
            seating.Seats.Select(seat => new StoredSeat(seat.Label, seat.Row, seat.Zone, seat.State, seat.OrderId?.Value, seat.HeldUntil)).ToList(), Options);
    }

    /// <summary>The stored JSON shape of a seat (state by name, the order as a plain GUID).</summary>
    private sealed record StoredSeat(string Label, string Row, string Zone, SeatState State, Guid? OrderId, DateTimeOffset? HeldUntil);
}
