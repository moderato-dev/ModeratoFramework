using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Seatings;

/// <summary>
/// What a hold gives the new order: its priced lines, the price level they were priced at, and when the hold lapses.
/// </summary>
/// <param name="Lines">One line per seat, priced.</param>
/// <param name="PriceLevel">The performance's price level at the hold.</param>
/// <param name="HeldUntil">When the hold lapses.</param>
public sealed record HeldSeats(IReadOnlyList<OrderLine> Lines, PriceLevel PriceLevel, DateTimeOffset HeldUntil);
