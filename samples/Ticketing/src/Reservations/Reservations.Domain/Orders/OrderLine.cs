using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Orders;

/// <summary>A ticket of an order: the seat and its price, fixed when the seat was held.</summary>
/// <param name="Seat">The seat's label.</param>
/// <param name="Row">Its row.</param>
/// <param name="Zone">Its zone.</param>
/// <param name="TicketType">The ticket type.</param>
/// <param name="UnitPriceInCents">Base price × demand factor, rounded to whole cents.</param>
public sealed record OrderLine(string Seat, string Row, string Zone, TicketType TicketType, int UnitPriceInCents);
