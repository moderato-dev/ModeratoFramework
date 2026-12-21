using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Seatings;

/// <summary>
/// A seat of the performance and who has it: free, held by an order until <see cref="HeldUntil"/>, or sold to an order.
/// Its seating changes it in place (a row of the seating's child table, ADR-0050).
/// </summary>
/// <param name="Label">The seat's label, unique in the hall.</param>
/// <param name="Row">Its row.</param>
/// <param name="Zone">Its zone (prices are per zone).</param>
/// <param name="State">The stored state; a lapsed hold counts as free (<see cref="StateAt"/>).</param>
/// <param name="OrderId">The order holding or owning it.</param>
/// <param name="HeldUntil">When a hold lapses.</param>
public sealed record Seat(
    string Label,
    string Row,
    string Zone,
    SeatState State,
    OrderId? OrderId,
    DateTimeOffset? HeldUntil)
{
    /// <summary>The stored state; a lapsed hold counts as free (<see cref="StateAt"/>).</summary>
    public SeatState State { get; private set; } = State;

    /// <summary>The order holding or owning it.</summary>
    public OrderId? OrderId { get; private set; } = OrderId;

    /// <summary>When a hold lapses.</summary>
    public DateTimeOffset? HeldUntil { get; private set; } = HeldUntil;

    /// <summary>A free seat.</summary>
    /// <param name="label">The label.</param>
    /// <param name="row">The row.</param>
    /// <param name="zone">The zone.</param>
    /// <returns>The seat.</returns>
    public static Seat Free(string label, string row, string zone) => new(label, row, zone, SeatState.Free, null, null);

    /// <summary>The state at <paramref name="now"/>: a hold that has lapsed is free.</summary>
    /// <param name="now">Now.</param>
    /// <returns>The state.</returns>
    public SeatState StateAt(DateTimeOffset now) =>
        State == SeatState.Held && HeldUntil <= now ? SeatState.Free : State;

    /// <summary>
    /// Whether another order than <paramref name="orderId"/> has the seat at <paramref name="now"/> (sold, or a live
    /// hold).
    /// </summary>
    /// <param name="orderId">The order asking.</param>
    /// <param name="now">Now.</param>
    /// <returns><see langword="true"/> when it is someone else's.</returns>
    public bool IsTakenFrom(OrderId orderId, DateTimeOffset now) =>
        StateAt(now) != SeatState.Free && OrderId != orderId;

    internal void Hold(OrderId orderId, DateTimeOffset heldUntil) =>
        (State, OrderId, HeldUntil) = (SeatState.Held, orderId, heldUntil);

    internal void Sell(OrderId orderId) => (State, OrderId, HeldUntil) = (SeatState.Sold, orderId, null);

    internal void Release() => (State, OrderId, HeldUntil) = (SeatState.Free, null, null);
}
