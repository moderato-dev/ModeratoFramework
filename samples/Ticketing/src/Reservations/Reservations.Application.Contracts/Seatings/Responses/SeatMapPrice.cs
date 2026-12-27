using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Contracts.Seatings.Responses;

/// <summary>The current price of a ticket type in a zone: Catalog's base price × the level's factor.</summary>
public sealed record SeatMapPrice
{
    /// <summary>The zone.</summary>
    /// <example>Stalls</example>
    public required string Zone { get; init; }

    /// <summary>The ticket type.</summary>
    /// <example>Adult</example>
    public required TicketType TicketType { get; init; }

    /// <summary>The price in euro cents.</summary>
    /// <example>2875</example>
    public required int PriceInCents { get; init; }
}
