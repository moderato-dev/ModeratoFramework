using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Orders;

public sealed record OrderLine(
    string Seat,
    string Row,
    string Zone,
    TicketType TicketType,
    int UnitPriceInCents
);
