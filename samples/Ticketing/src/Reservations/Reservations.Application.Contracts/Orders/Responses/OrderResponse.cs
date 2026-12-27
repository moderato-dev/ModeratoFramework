using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.Orders.Responses;

/// <summary>An order with its lines, discount and totals.</summary>
public sealed record OrderResponse
{
    /// <summary>The order's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required OrderId OrderId { get; init; }

    /// <summary>The performance.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public required PerformanceId PerformanceId { get; init; }

    /// <summary>Where the order is.</summary>
    /// <example>Pending</example>
    public required OrderState State { get; init; }

    /// <summary>The price level the lines were priced at.</summary>
    /// <example>Normal</example>
    public required PriceLevel PriceLevel { get; init; }

    /// <summary>One line per seat.</summary>
    public required IReadOnlyList<OrderLineResponse> Lines { get; init; }

    /// <summary>The undiscounted total, in euro cents.</summary>
    /// <example>10000</example>
    public required int SubtotalInCents { get; init; }

    /// <summary>The discount, when there is one.</summary>
    public OrderDiscountResponse? Discount { get; init; }

    /// <summary>What the buyer pays, in euro cents.</summary>
    /// <example>9000</example>
    public required int TotalInCents { get; init; }

    /// <summary>ISO 4217.</summary>
    /// <example>EUR</example>
    public required string Currency { get; init; }

    /// <summary>When the seats were held, UTC.</summary>
    /// <example>2026-12-11T09:00:00+00:00</example>
    public required DateTimeOffset PlacedAt { get; init; }

    /// <summary>When the hold lapses, UTC.</summary>
    /// <example>2026-12-11T09:15:00+00:00</example>
    public required DateTimeOffset ExpiresAt { get; init; }

    /// <summary>When it was paid, UTC.</summary>
    /// <example>2026-12-11T09:10:00+00:00</example>
    public DateTimeOffset? PaidAt { get; init; }

    /// <summary>Why it was cancelled.</summary>
    /// <example>ByCustomer</example>
    public CancellationReason? CancellationReason { get; init; }

    /// <summary>The version (also the ETag).</summary>
    /// <example>1</example>
    public required long Version { get; init; }
}
