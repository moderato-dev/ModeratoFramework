using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The price list names a zone × ticket type twice.</summary>
/// <param name="ZoneName">The zone.</param>
/// <param name="TicketType">The ticket type.</param>
public sealed record DuplicatePriceError(string ZoneName, TicketType TicketType) : InvalidError("performances.price-duplicate");
