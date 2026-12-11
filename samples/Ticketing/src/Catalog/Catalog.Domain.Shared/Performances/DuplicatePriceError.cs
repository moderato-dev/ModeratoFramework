using Moderato.Results;

namespace Catalog.Domain.Shared.Performances;

/// <summary>The price list names a zone × ticket type twice (400 on <c>Prices</c>).</summary>
/// <param name="ZoneName">The zone.</param>
/// <param name="TicketType">The ticket type.</param>
public sealed record DuplicatePriceError(string ZoneName, TicketType TicketType) : DomainError("performances.price-duplicate");
