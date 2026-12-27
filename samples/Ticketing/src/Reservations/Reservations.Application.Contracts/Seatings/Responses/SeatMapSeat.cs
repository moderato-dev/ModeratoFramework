using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.Seatings.Responses;

/// <summary>A seat on the seat map.</summary>
public sealed record SeatMapSeat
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

    /// <summary>Free, held or sold.</summary>
    /// <example>Free</example>
    public required SeatState State { get; init; }
}
