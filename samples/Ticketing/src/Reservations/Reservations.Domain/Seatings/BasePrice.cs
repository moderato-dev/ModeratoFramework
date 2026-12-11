using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Seatings;

/// <summary>Catalog's price of a ticket type in a zone, before the demand factor.</summary>
/// <param name="Zone">The zone.</param>
/// <param name="TicketType">The ticket type.</param>
/// <param name="PriceInCents">The base price in euro cents.</param>
public sealed record BasePrice(string Zone, TicketType TicketType, int PriceInCents);
