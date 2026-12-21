using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

public union PutPerformanceOnSaleError(
    PerformanceErrors.NotFound,
    PerformanceErrors.NotDraft,
    PerformanceErrors.StartNotInFuture,
    PerformanceErrors.PriceListIncomplete,
    ConcurrencyConflictError)
{
    public static implicit operator PutPerformanceOnSaleError(PutPerformanceOnSaleRuleError error) => error switch
    {
        PerformanceErrors.NotDraft e => e,
        PerformanceErrors.StartNotInFuture e => e,
        PerformanceErrors.PriceListIncomplete e => e,
    };
}
