using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Seatings;

public sealed record SeatRequest(string Seat, TicketType TicketType);
