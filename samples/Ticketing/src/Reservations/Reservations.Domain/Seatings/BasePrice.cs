using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Seatings;

public sealed record BasePrice(string Zone, TicketType TicketType, int PriceInCents);
