using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The price list lacks a price for some zone × ticket type, so the performance cannot go on sale.</summary>
/// <param name="Missing">Combinations without a price.</param>
/// <param name="Required">Combinations the hall needs: zones × ticket types.</param>
public sealed record PriceListIncompleteError(int Missing, int Required) : RuleViolationError("performances.price-list-incomplete");
