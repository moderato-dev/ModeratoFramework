using Reservations.Domain.Shared.DiscountCodes;

namespace Reservations.Application.Contracts.DiscountCodes.Responses;

/// <summary>The new discount code.</summary>
public sealed record CreateDiscountCodeResponse
{
    /// <summary>Its ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d50</example>
    public required DiscountCodeId DiscountCodeId { get; init; }

    /// <summary>The code as stored (upper-case).</summary>
    /// <example>SPRING20</example>
    public required string Code { get; init; }
}
