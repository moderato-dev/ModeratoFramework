using Moderato.Domain;
using Moderato.Results;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Domain.Seatings;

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

    public PerformanceId Id { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public IReadOnlyList<Seat> Seats => _seats;

    public PriceLevel PriceLevel { get; private set; }

    public SalesClosedReason? ClosedReason { get; private set; }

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

    public static Seating FromStorage(
        PerformanceId id,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        IEnumerable<Seat> seats,
        PriceLevel priceLevel,
        SalesClosedReason? closedReason,
        long version) =>
        new(id, startsAt, endsAt, seats, priceLevel, closedReason, version);

    public decimal OccupancyAt(DateTimeOffset now) =>
        (decimal)_seats.Count(seat => seat.StateAt(now) != SeatState.Free) / _seats.Count;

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

    public bool Release(OrderId orderId)
    {
        var held = _seats.Where(seat => seat.State == SeatState.Held && seat.OrderId == orderId).ToList();
        foreach (var seat in held)
            seat.Release();
        return held.Count > 0;
    }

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

    public bool Close(SalesClosedReason reason)
    {
        if (reason == SalesClosedReason.Started)
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Sales stop at the start by themselves.");

        if (ClosedReason is not null)
            return false;

        ClosedReason = reason;
        return true;
    }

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
