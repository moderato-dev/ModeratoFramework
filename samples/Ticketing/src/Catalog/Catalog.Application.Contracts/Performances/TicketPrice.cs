using System.ComponentModel.DataAnnotations;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;

namespace Catalog.Application.Contracts.Performances;

/// <summary>The price of one ticket type in one zone.</summary>
public sealed record TicketPrice
{
    /// <summary>The zone's name, as in the hall's layout.</summary>
    /// <example>Stalls</example>
    [Required, MaxLength(HallConstants.ZoneNameMaxLength)]
    public required string Zone { get; init; }

    /// <summary>The ticket type.</summary>
    /// <example>Adult</example>
    [Required]
    public required TicketType TicketType { get; init; }

    /// <summary>The price in euro cents.</summary>
    /// <example>2500</example>
    [Range(0, PerformanceConstants.MaxPriceInCents)]
    public required int PriceInCents { get; init; }
}
