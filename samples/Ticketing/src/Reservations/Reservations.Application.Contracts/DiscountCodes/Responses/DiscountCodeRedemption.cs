using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Contracts.DiscountCodes.Responses;

/// <summary>A paid order that redeemed a discount code.</summary>
public sealed record DiscountCodeRedemption
{
    /// <summary>The order.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d60</example>
    public required OrderId OrderId { get; init; }

    /// <summary>When it was paid.</summary>
    /// <example>2026-12-10T19:30:00+00:00</example>
    public DateTimeOffset? PaidAt { get; init; }

    /// <summary>The order's total after the discount, in cents.</summary>
    /// <example>4000</example>
    public required int TotalInCents { get; init; }
}
