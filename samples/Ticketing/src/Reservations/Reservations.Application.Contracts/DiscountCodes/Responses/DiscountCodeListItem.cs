using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.DiscountCodes.Responses;

/// <summary>A discount code in a list.</summary>
public sealed record DiscountCodeListItem
{
    /// <summary>Its ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d50</example>
    public required DiscountCodeId DiscountCodeId { get; init; }

    /// <summary>The code.</summary>
    /// <example>SPRING20</example>
    public required string Code { get; init; }

    /// <summary>The percentage off.</summary>
    /// <example>20</example>
    public required int Percentage { get; init; }

    /// <summary>Valid from.</summary>
    /// <example>2026-12-01T00:00:00+00:00</example>
    public required DateTimeOffset ValidFrom { get; init; }

    /// <summary>Valid until.</summary>
    /// <example>2027-01-01T00:00:00+00:00</example>
    public required DateTimeOffset ValidUntil { get; init; }

    /// <summary>The maximum of redemptions.</summary>
    /// <example>100</example>
    public required int MaxRedemptions { get; init; }

    /// <summary>Redemptions so far (paid orders).</summary>
    /// <example>12</example>
    public required int Redemptions { get; init; }

    /// <summary>The only performance it applies to, if any.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public PerformanceId? PerformanceId { get; init; }

    /// <summary>The performance's title now; <c>null</c> without a performance or when it no longer exists.</summary>
    /// <example>Swan Lake</example>
    public string? PerformanceTitle { get; init; }

    /// <summary>Whether it can still be applied.</summary>
    /// <example>true</example>
    public required bool IsActive { get; init; }
}
