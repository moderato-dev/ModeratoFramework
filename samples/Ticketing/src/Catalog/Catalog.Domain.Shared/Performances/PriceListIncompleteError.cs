using Moderato.Results;

namespace Catalog.Domain.Shared.Performances;

/// <summary>The price list lacks a price for some zone × ticket type, so the performance cannot go on sale (422).</summary>
/// <param name="Missing">Combinations without a price.</param>
/// <param name="Required">Combinations the hall needs: zones × ticket types.</param>
public sealed record PriceListIncompleteError(int Missing, int Required) : DomainError("performances.price-list-incomplete");
