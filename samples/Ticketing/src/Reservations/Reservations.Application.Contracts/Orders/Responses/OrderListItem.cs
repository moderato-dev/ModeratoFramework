using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.Orders.Responses;

/// <summary>An order in a list.</summary>
public sealed record OrderListItem
{
    /// <summary>The order's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required OrderId OrderId { get; init; }

    /// <summary>The performance.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public required PerformanceId PerformanceId { get; init; }

    /// <summary>The performance's title now; <c>null</c> without a performance or when it no longer exists.</summary>
    /// <example>Swan Lake</example>
    public string? PerformanceTitle { get; init; }

    /// <summary>The customer (user ID).</summary>
    /// <example>customer-1</example>
    public required string CustomerId { get; init; }

    /// <summary>Where the order is.</summary>
    /// <example>Paid</example>
    public required OrderState State { get; init; }

    /// <summary>The number of tickets.</summary>
    /// <example>2</example>
    public required int Tickets { get; init; }

    /// <summary>What the buyer pays, in euro cents.</summary>
    /// <example>5000</example>
    public required int TotalInCents { get; init; }

    /// <summary>When the seats were held, UTC.</summary>
    /// <example>2026-12-11T09:00:00+00:00</example>
    public required DateTimeOffset PlacedAt { get; init; }

    /// <summary>When the hold lapses, UTC.</summary>
    /// <example>2026-12-11T09:15:00+00:00</example>
    public required DateTimeOffset ExpiresAt { get; init; }
}
