using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Contracts.Orders.Responses;

/// <summary>A ticket of an order.</summary>
public sealed record OrderLineResponse
{
    /// <summary>The seat's label.</summary>
    /// <example>A1</example>
    public required string Seat { get; init; }

    /// <summary>Its row.</summary>
    /// <example>A</example>
    public required string Row { get; init; }

    /// <summary>Its zone.</summary>
    /// <example>Stalls</example>
    public required string Zone { get; init; }

    /// <summary>The ticket type.</summary>
    /// <example>Adult</example>
    public required TicketType TicketType { get; init; }

    /// <summary>The price fixed at the hold, in euro cents.</summary>
    /// <example>2500</example>
    public required int UnitPriceInCents { get; init; }
}
