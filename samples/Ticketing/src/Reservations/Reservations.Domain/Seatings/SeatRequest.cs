using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Seatings;

/// <summary>A seat a customer wants, with the kind of ticket.</summary>
/// <param name="Seat">The seat's label.</param>
/// <param name="TicketType">The ticket type.</param>
public sealed record SeatRequest(string Seat, TicketType TicketType);
