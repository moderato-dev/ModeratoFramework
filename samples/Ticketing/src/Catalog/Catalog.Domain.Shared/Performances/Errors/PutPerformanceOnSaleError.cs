using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>Why PutPerformanceOnSale fails.</summary>
public union PutPerformanceOnSaleError(
    PerformanceNotFoundError, PerformanceNotDraftError, PerformanceStartNotInFutureError, PriceListIncompleteError, ConcurrencyConflictError)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator PutPerformanceOnSaleError(PutPerformanceOnSaleRuleError error) => error switch
    {
        PerformanceNotDraftError e => e,
        PerformanceStartNotInFutureError e => e,
        PriceListIncompleteError e => e,
    };
}
