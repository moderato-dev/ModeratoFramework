using System.ComponentModel.DataAnnotations;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.Orders.Requests;

/// <summary>A seat to hold and the ticket type for it.</summary>
public sealed record SeatSelection
{
    /// <summary>The seat's label.</summary>
    /// <example>A1</example>
    [Required, MaxLength(SeatingConstants.LabelMaxLength)]
    public required string Seat { get; init; }

    /// <summary>The ticket type.</summary>
    /// <example>Adult</example>
    [Required]
    public required TicketType TicketType { get; init; }
}
