using System.ComponentModel.DataAnnotations;

namespace Catalog.Application.Contracts.Performances.Requests;

/// <summary>
/// The draft's whole price list; may be incomplete until it goes on sale. Each zone × ticket type at most once.
/// </summary>
public sealed record SetPriceListRequest
{
    /// <summary>The prices.</summary>
    /// <example>[{"zone":"Stalls","ticketType":"Adult","priceInCents":2500}]</example>
    [Required]
    public required IReadOnlyList<TicketPrice> Prices { get; init; }
}
