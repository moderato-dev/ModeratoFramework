using System.ComponentModel.DataAnnotations;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.Orders.Requests;

/// <summary>Hold seats of a performance for 15 minutes: creates a pending order with the prices of now.</summary>
public sealed record PlaceOrderRequest
{
    /// <summary>The performance.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    [Required]
    public required PerformanceId PerformanceId { get; init; }

    /// <summary>The seats, each with a ticket type: at least one, at most 8 (a business rule: 422).</summary>
    [Required, MinLength(1)]
    public required IReadOnlyList<SeatSelection> Seats { get; init; }
}
