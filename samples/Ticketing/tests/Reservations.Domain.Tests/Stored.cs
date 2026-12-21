using Microsoft.Extensions.Time.Testing;
using Moderato.Testing;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Tests;

/// <summary>
/// Stored aggregates to build on, valid by default; "now" is 2026-12-11 09:00 UTC and the performance starts in 7 days.
/// </summary>
internal static class Stored
{
    public static readonly DateTimeOffset Now = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    public static readonly PerformanceId PerformanceId = new(Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48"));

    public static readonly PerformanceId OtherPerformanceId = new(Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d49"));

    public static readonly OrderId OrderId = new(Guid.Parse("0193a6f2-7c41-7d2e-9b10-000000000001"));

    public static readonly OrderId OtherOrderId = new(Guid.Parse("0193a6f2-7c41-7d2e-9b10-000000000002"));

    private static readonly string[] Zones = ["Stalls", "Balcony"];

    public static FakeTimeProvider Clock() => new(Now);

    /// <summary>Stalls A1–A3, B1–B3; Balcony C1, C2.</summary>
    public static IReadOnlyList<Seat> SmallHall() =>
    [
        Seat.Free("A1", "A", "Stalls"), Seat.Free("A2", "A", "Stalls"), Seat.Free("A3", "A", "Stalls"),
        Seat.Free("B1", "B", "Stalls"), Seat.Free("B2", "B", "Stalls"), Seat.Free("B3", "B", "Stalls"),
        Seat.Free("C1", "C", "Balcony"), Seat.Free("C2", "C", "Balcony"),
    ];

    /// <summary>One zone of <paramref name="count"/> seats S1…Sn.</summary>
    public static IReadOnlyList<Seat> HallOf(int count) =>
        [.. Enumerable.Range(1, count).Select(n => Seat.Free($"S{n}", "R", "Stalls"))];

    /// <summary>Adult 2500, Child 1200, Senior 1800, Student 1500 in the Stalls; 500 less on the Balcony.</summary>
    public static BasePrices Prices() => BasePrices.From(
        from zone in Zones
        from type in Enum.GetValues<TicketType>()
        select new BasePrice(zone, type, BaseOf(type) - (zone == "Balcony" ? 500 : 0)));

    public static Seating Seating(
        IReadOnlyList<Seat>? seats = null,
        TimeSpan? startsIn = null,
        PriceLevel level = PriceLevel.Normal,
        SalesClosedReason? closed = null) =>
        global::Reservations.Domain.Seatings.Seating.FromStorage(
            PerformanceId,
            Now + (startsIn ?? TimeSpan.FromDays(7)),
            Now + (startsIn ?? TimeSpan.FromDays(7)) + TimeSpan.FromHours(2),
            seats ?? SmallHall(),
            level,
            closed,
            version: 3);

    public static IReadOnlyList<SeatRequest> Adults(params string[] seats) =>
        [.. seats.Select(seat => new SeatRequest(seat, TicketType.Adult))];

    /// <summary>
    /// A pending order of <paramref name="seats"/> adult Stalls seats at 2500, held until 15 minutes after now.
    /// </summary>
    public static Order Pending(int seats = 2, AppliedDiscountCode? code = null) =>
        StoredOrder(OrderState.Pending, Lines(seats), code, buyer: null, paymentId: null);

    public static Order AwaitingPayment(int seats = 2, AppliedDiscountCode? code = null) =>
        StoredOrder(OrderState.AwaitingPayment, Lines(seats), code, Buyer(), paymentId: null);

    public static Order Paid(Guid paymentId, int seats = 2) =>
        StoredOrder(OrderState.Paid, Lines(seats), null, Buyer(), paymentId);

    public static Order InState(OrderState state) =>
        StoredOrder(state, Lines(2), null, Buyer(), state == OrderState.Paid ? Guid.NewGuid() : null);

    public static Buyer Buyer() =>
        global::Reservations.Domain.Orders.Buyer.Create("ada@example.com", "Ada Lovelace").AssertSuccess();

    public static IReadOnlyList<OrderLine> Lines(int seats, int unitPrice = 2500) =>
        [.. Enumerable.Range(1, seats).Select(n => new OrderLine($"S{n}", "R", "Stalls", TicketType.Adult, unitPrice))];

    public static DiscountCode Code(
        int percentage = 20,
        PerformanceId? performanceId = null,
        int maxRedemptions = 100,
        bool isActive = true,
        IEnumerable<OrderId>? redemptions = null) =>
        DiscountCode.FromStorage(
            new DiscountCodeId(Guid.Parse("0193a6f2-7c41-7d2e-9b10-00000000c0de")),
            "SPRING20",
            percentage,
            Now.AddDays(-1),
            Now.AddDays(30),
            maxRedemptions,
            performanceId,
            isActive,
            redemptions ?? [],
            version: 1);

    public static AppliedDiscountCode Applied(int percentage) =>
        new(new DiscountCodeId(Guid.Parse("0193a6f2-7c41-7d2e-9b10-00000000c0de")), "SPRING20", percentage);

    private static Order StoredOrder(
        OrderState state,
        IReadOnlyList<OrderLine> lines,
        AppliedDiscountCode? code,
        Buyer? buyer,
        Guid? paymentId) =>
        Order.FromStorage(
            OrderId,
            PerformanceId,
            "customer-1",
            lines,
            PriceLevel.Normal,
            state,
            Now,
            Now.AddMinutes(SeatingConstants.HoldMinutes),
            code,
            buyer,
            paymentId,
            paymentId is null ? null : Now.AddMinutes(5),
            null,
            null,
            [],
            version: 2);

    private static int BaseOf(TicketType type) => type switch
    {
        TicketType.Adult => 2500,
        TicketType.Child => 1200,
        TicketType.Senior => 1800,
        TicketType.Student => 1500,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };
}
