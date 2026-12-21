using Moderato.Domain;
using Moderato.Results;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Domain.Seatings;

/// <summary>
/// The seats of one performance on sale and who has them, plus its price level. Holds are all or nothing, at most 8
/// seats per order, valid 15 minutes; a lapsed hold counts as free. Two holds of the same seat at once: both load the
/// same version, the second save is a conflict (409), its retry sees the seat taken. Keyed by the performance (one
/// seating per performance).
/// </summary>
public sealed class Seating : AggregateRoot
{
    private readonly List<Seat> _seats = [];
    private Dictionary<string, Seat>? _byLabel;

#pragma warning disable CS8618 // EF Core binds this one and sets every mapped member (ADR-0050).
    private Seating()
    {
    }
#pragma warning restore CS8618

    private Seating(
        PerformanceId id,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        IEnumerable<Seat> seats,
        PriceLevel priceLevel,
        SalesClosedReason? closedReason,
        long version)
        : base(version)
    {
        Id = id;
        StartsAt = startsAt;
        EndsAt = endsAt;
        _seats.AddRange(seats);
        PriceLevel = priceLevel;
        ClosedReason = closedReason;
    }

    /// <summary>The performance (also the seating's ID).</summary>
    public PerformanceId Id { get; private set; }

    /// <summary>When the performance starts: no holds from then on.</summary>
    public DateTimeOffset StartsAt { get; private set; }

    /// <summary>When it ends.</summary>
    public DateTimeOffset EndsAt { get; private set; }

    /// <summary>Every seat, in layout order.</summary>
    public IReadOnlyList<Seat> Seats => _seats;

    /// <summary>The current price level (recalculated by a job; an order fixes its prices when it holds).</summary>
    public PriceLevel PriceLevel { get; private set; }

    /// <summary>Why no more holds are taken, or <see langword="null"/> while selling.</summary>
    public SalesClosedReason? ClosedReason { get; private set; }

    /// <summary>
    /// Opens the seating of a performance that went on sale: every seat free, the price level for an empty hall.
    /// </summary>
    /// <param name="id">The performance.</param>
    /// <param name="startsAt">Its start.</param>
    /// <param name="endsAt">Its end.</param>
    /// <param name="seats">Its seats, free.</param>
    /// <param name="time">The clock.</param>
    /// <returns>The seating.</returns>
    public static Seating Open(
        PerformanceId id,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        IEnumerable<Seat> seats,
        TimeProvider time)
    {
        var free = seats.ToList();
        if (free.Count == 0 || free.Exists(seat => seat.State != SeatState.Free))
            throw new ArgumentException("A seating opens with free seats.", nameof(seats));

        return new Seating(
            id,
            startsAt,
            endsAt,
            free,
            DemandPricingPolicy.LevelFor(0m, startsAt - time.GetUtcNow()),
            closedReason: null,
            version: 0);
    }

    /// <summary>Rebuilds a stored seating without checks.</summary>
    /// <param name="id">ID.</param>
    /// <param name="startsAt">Start.</param>
    /// <param name="endsAt">End.</param>
    /// <param name="seats">Seats.</param>
    /// <param name="priceLevel">Level.</param>
    /// <param name="closedReason">Closed reason.</param>
    /// <param name="version">Stored version.</param>
    /// <returns>The seating.</returns>
    public static Seating FromStorage(
        PerformanceId id,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        IEnumerable<Seat> seats,
        PriceLevel priceLevel,
        SalesClosedReason? closedReason,
        long version) =>
        new(id, startsAt, endsAt, seats, priceLevel, closedReason, version);

    /// <summary>The share of seats sold or held (live holds only) at <paramref name="now"/>, 0–1.</summary>
    /// <param name="now">Now.</param>
    /// <returns>The occupancy.</returns>
    public decimal OccupancyAt(DateTimeOffset now) =>
        (decimal)_seats.Count(seat => seat.StateAt(now) != SeatState.Free) / _seats.Count;

    /// <summary>
    /// Holds seats for a new order, all or nothing, priced at the current level for
    /// <see cref="SeatingConstants.HoldMinutes"/> minutes.
    /// </summary>
    /// <param name="orderId">The new order.</param>
    /// <param name="requests">The seats and ticket types (at least one).</param>
    /// <param name="prices">Catalog's base prices.</param>
    /// <param name="time">The clock.</param>
    /// <returns>The priced lines and the end of the hold, or the rule it breaks.</returns>
    public Result<HeldSeats, HoldSeatsRuleError> Hold(
        OrderId orderId,
        IReadOnlyCollection<SeatRequest> requests,
        BasePrices prices,
        TimeProvider time)
    {
        if (requests.Count == 0)
            throw new ArgumentException("Hold at least one seat.", nameof(requests));

        var now = time.GetUtcNow();
        if (ClosedReason is { } reason)
            return (HoldSeatsRuleError)new SeatingErrors.SalesClosed(reason);

        if (now >= StartsAt)
            return (HoldSeatsRuleError)new SeatingErrors.SalesClosed(SalesClosedReason.Started);

        if (requests.Count > SeatingConstants.MaxSeatsPerOrder)
            return (HoldSeatsRuleError)new SeatingErrors.TooManySeats(
                requests.Count,
                SeatingConstants.MaxSeatsPerOrder);

        var duplicates = requests.GroupBy(request => request.Seat, StringComparer.Ordinal).Where(
            group => group.Count() > 1).Select(group => group.Key).ToList();
        if (duplicates.Count > 0)
            return (HoldSeatsRuleError)new SeatingErrors.DuplicateSeats(Labels(duplicates));

        var unknown = requests.Where(
            request => !BySeatLabel.ContainsKey(request.Seat)).Select(request => request.Seat).ToList();
        if (unknown.Count > 0)
            return (HoldSeatsRuleError)new SeatingErrors.UnknownSeats(Labels(unknown));

        var unavailable = requests.Where(request => SeatOf(request.Seat).IsTakenFrom(orderId, now)).Select(
            request => request.Seat).ToList();
        if (unavailable.Count > 0)
            return (HoldSeatsRuleError)new SeatingErrors.SeatsUnavailable(Labels(unavailable));

        var heldUntil = now.AddMinutes(SeatingConstants.HoldMinutes);
        var lines = requests.Select(request =>
        {
            var seat = SeatOf(request.Seat);
            return new OrderLine(seat.Label, seat.Row, seat.Zone, request.TicketType,
                DemandPricingPolicy.UnitPrice(prices.PriceOf(seat.Zone, request.TicketType), PriceLevel));
        }).ToList();
        foreach (var request in requests)
            SeatOf(request.Seat).Hold(orderId, heldUntil);
        return new HeldSeats(lines, PriceLevel, heldUntil);
    }

    /// <summary>Frees the seats the order holds (cancelled or expired); sold seats stay sold. Idempotent.</summary>
    /// <param name="orderId">The order.</param>
    /// <returns>Whether a seat was freed.</returns>
    public bool Release(OrderId orderId)
    {
        var held = _seats.Where(seat => seat.State == SeatState.Held && seat.OrderId == orderId).ToList();
        foreach (var seat in held)
            seat.Release();
        return held.Count > 0;
    }

    /// <summary>
    /// Sells the seats of a paid order: each must be the order's (held, even lapsed), or free. Idempotent; all or
    /// nothing.
    /// </summary>
    /// <param name="orderId">The paid order.</param>
    /// <param name="seats">Its seats.</param>
    /// <param name="time">The clock.</param>
    /// <returns>Success, or the seats someone else has meanwhile.</returns>
    public Result<SeatingErrors.SeatsUnavailable> Sell(
        OrderId orderId,
        IReadOnlyCollection<string> seats,
        TimeProvider time)
    {
        var now = time.GetUtcNow();
        var taken = seats.Where(label => SeatOf(label).IsTakenFrom(orderId, now)).ToList();
        if (taken.Count > 0)
            return new SeatingErrors.SeatsUnavailable(Labels(taken));

        foreach (var label in seats)
            SeatOf(label).Sell(orderId);
        return Result.Ok();
    }

    /// <summary>
    /// Takes no more holds: Catalog cancelled or completed the performance. Idempotent: the first reason stays.
    /// </summary>
    /// <param name="reason"><see cref="SalesClosedReason.Cancelled"/> or
    /// <see cref="SalesClosedReason.Completed"/>.</param>
    /// <returns>Whether it closed now.</returns>
    public bool Close(SalesClosedReason reason)
    {
        if (reason == SalesClosedReason.Started)
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Sales stop at the start by themselves.");

        if (ClosedReason is not null)
            return false;

        ClosedReason = reason;
        return true;
    }

    /// <summary>Sets the price level for the current occupancy and time until the start; nothing once closed.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>Whether the level changed.</returns>
    public bool RecalculatePriceLevel(TimeProvider time)
    {
        if (ClosedReason is not null)
            return false;

        var now = time.GetUtcNow();
        var level = DemandPricingPolicy.LevelFor(OccupancyAt(now), StartsAt - now);
        if (level == PriceLevel)
            return false;

        PriceLevel = level;
        return true;
    }

    private Dictionary<string, Seat> BySeatLabel =>
        _byLabel ??= _seats.ToDictionary(seat => seat.Label, StringComparer.Ordinal);

    private Seat SeatOf(string label) =>
        BySeatLabel.TryGetValue(label, out var seat)
            ? seat
            : throw new ArgumentException($"Performance {Id} has no seat {label}.", nameof(label));

    private static string Labels(IEnumerable<string> labels) => string.Join(", ", labels);
}
