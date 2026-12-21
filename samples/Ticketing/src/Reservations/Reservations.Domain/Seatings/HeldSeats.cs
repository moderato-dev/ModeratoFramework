using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Seatings;

public sealed record HeldSeats(IReadOnlyList<OrderLine> Lines, PriceLevel PriceLevel, DateTimeOffset HeldUntil);
