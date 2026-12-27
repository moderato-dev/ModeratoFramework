using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.DiscountCodes.Queries;

/// <summary>A page of discount codes (HTTP <c>QUERY</c>), by code (then ID); every filter is optional.</summary>
public sealed record FindDiscountCodesQuery : PageRequest, IQuery<PagedResult<DiscountCodeListItem>>
{
    /// <summary>Only codes starting with this text (case does not matter).</summary>
    /// <example>SPR</example>
    [MaxLength(DiscountCodeConstants.CodeMaxLength)]
    public string? CodeStartsWith { get; init; }

    /// <summary>Only active (or only deactivated) codes.</summary>
    /// <example>true</example>
    public bool? IsActive { get; init; }

    /// <summary>Only codes restricted to this performance.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public PerformanceId? PerformanceId { get; init; }
}
