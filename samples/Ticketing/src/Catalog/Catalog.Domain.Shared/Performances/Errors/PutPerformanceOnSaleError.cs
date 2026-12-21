using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>Why PutPerformanceOnSale fails.</summary>
public union PutPerformanceOnSaleError(
    PerformanceErrors.NotFound,
    PerformanceErrors.NotDraft,
    PerformanceErrors.StartNotInFuture,
    PerformanceErrors.PriceListIncomplete,
    ConcurrencyConflictError)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator PutPerformanceOnSaleError(PutPerformanceOnSaleRuleError error) => error switch
    {
        PerformanceErrors.NotDraft e => e,
        PerformanceErrors.StartNotInFuture e => e,
        PerformanceErrors.PriceListIncomplete e => e,
    };
}
