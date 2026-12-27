using System.ComponentModel.DataAnnotations;
using Reservations.Domain.Shared.DiscountCodes;

namespace Reservations.Application.Contracts.Orders.Requests;

/// <summary>A discount code to apply to a pending order.</summary>
public sealed record ApplyDiscountCodeRequest
{
    /// <summary>The code (case does not matter).</summary>
    /// <example>SPRING20</example>
    [Required, MaxLength(DiscountCodeConstants.CodeMaxLength)]
    public required string Code { get; init; }
}
