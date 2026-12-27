using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.DiscountCodes.Responses;

/// <summary>
/// A discount code for the back office: definition, usage, status now and the orders that redeemed it.
/// </summary>
public sealed record DiscountCodeResponse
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

    /// <summary>Valid from (inclusive).</summary>
    /// <example>2026-12-01T00:00:00+00:00</example>
    public required DateTimeOffset ValidFrom { get; init; }

    /// <summary>Valid until (exclusive).</summary>
    /// <example>2027-01-01T00:00:00+00:00</example>
    public required DateTimeOffset ValidUntil { get; init; }

    /// <summary>The maximum of redemptions.</summary>
    /// <example>100</example>
    public required int MaxRedemptions { get; init; }

    /// <summary>Redemptions so far (paid orders).</summary>
    /// <example>12</example>
    public required int Redemptions { get; init; }

    /// <summary>Redemptions left.</summary>
    /// <example>88</example>
    public required int RemainingRedemptions { get; init; }

    /// <summary>The only performance it applies to, if any.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public PerformanceId? PerformanceId { get; init; }

    /// <summary>Where it stands now.</summary>
    /// <example>Active</example>
    public required DiscountCodeStatus Status { get; init; }

    /// <summary>The paid orders that redeemed it, by payment time.</summary>
    public required IReadOnlyList<DiscountCodeRedemption> RedeemedBy { get; init; }
}
