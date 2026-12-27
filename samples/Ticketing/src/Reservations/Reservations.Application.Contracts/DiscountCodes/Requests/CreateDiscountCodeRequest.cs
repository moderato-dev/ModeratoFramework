using System.ComponentModel.DataAnnotations;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.DiscountCodes.Requests;

/// <summary>A new discount code.</summary>
public sealed record CreateDiscountCodeRequest
{
    /// <summary>The code customers enter: 3–32 letters, digits and inner hyphens (stored upper-case).</summary>
    /// <example>SPRING20</example>
    [Required, MaxLength(DiscountCodeConstants.CodeMaxLength)]
    public required string Code { get; init; }

    /// <summary>The percentage off, 1–100 (the total never drops below half).</summary>
    /// <example>20</example>
    [Range(DiscountCodeConstants.MinPercentage, DiscountCodeConstants.MaxPercentage)]
    public required int Percentage { get; init; }

    /// <summary>Valid from, inclusive.</summary>
    /// <example>2026-12-01T00:00:00+00:00</example>
    [Required]
    public required DateTimeOffset ValidFrom { get; init; }

    /// <summary>Valid until, exclusive; after <see cref="ValidFrom"/>.</summary>
    /// <example>2027-01-01T00:00:00+00:00</example>
    [Required]
    public required DateTimeOffset ValidUntil { get; init; }

    /// <summary>At most this many paid orders may use it.</summary>
    /// <example>100</example>
    [Range(1, DiscountCodeConstants.MaxRedemptionsLimit)]
    public required int MaxRedemptions { get; init; }

    /// <summary>The only performance it applies to; absent for every performance.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public PerformanceId? PerformanceId { get; init; }
}
