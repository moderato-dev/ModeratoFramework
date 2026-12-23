using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Seatings;

public sealed record Seat(
    string Label,
    string Row,
    string Zone,
    SeatState State,
    OrderId? OrderId,
    DateTimeOffset? HeldUntil
)
{
    public SeatState State { get; private set; } = State;
    public OrderId? OrderId { get; private set; } = OrderId;
    public DateTimeOffset? HeldUntil { get; private set; } = HeldUntil;
    public static Seat Free(string label, string row, string zone) => new(label, row, zone, SeatState.Free, null, null);

    public SeatState StateAt(DateTimeOffset now) =>
        State == SeatState.Held && HeldUntil <= now ? SeatState.Free : State;

    public bool IsTakenFrom(OrderId orderId, DateTimeOffset now) =>
        StateAt(now) != SeatState.Free && OrderId != orderId;

    internal void Hold(OrderId orderId, DateTimeOffset heldUntil) =>
        (State, OrderId, HeldUntil) = (SeatState.Held, orderId, heldUntil);

    internal void Sell(OrderId orderId) => (State, OrderId, HeldUntil) = (SeatState.Sold, orderId, null);

    internal void Release() => (State, OrderId, HeldUntil) = (SeatState.Free, null, null);
}
