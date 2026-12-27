using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.Seatings.Responses;

/// <summary>
/// The seat map of a performance: every seat with its state, and the current price of every ticket type per zone.
/// </summary>
public sealed record SeatMapResponse
{
    /// <summary>The performance.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public required PerformanceId PerformanceId { get; init; }

    /// <summary>When it starts, UTC: sales stop then.</summary>
    /// <example>2026-12-18T19:00:00+00:00</example>
    public required DateTimeOffset StartsAt { get; init; }

    /// <summary>The current demand level of the prices.</summary>
    /// <example>Normal</example>
    public required PriceLevel PriceLevel { get; init; }

    /// <summary>Sold and held seats, in percent of all seats (rounded down).</summary>
    /// <example>40</example>
    public required int OccupancyPercentage { get; init; }

    /// <summary>At most this many seats in one order.</summary>
    /// <example>8</example>
    public required int MaxSeatsPerOrder { get; init; }

    /// <summary>Why holds are no longer taken, or absent while on sale.</summary>
    /// <example>Cancelled</example>
    public SalesClosedReason? ClosedReason { get; init; }

    /// <summary>Every seat, in layout order; a lapsed hold shows as free.</summary>
    public required IReadOnlyList<SeatMapSeat> Seats { get; init; }

    /// <summary>The price per zone and ticket type at the current level.</summary>
    public required IReadOnlyList<SeatMapPrice> Prices { get; init; }

    /// <summary>The version (also the ETag).</summary>
    /// <example>3</example>
    public required long Version { get; init; }
}
