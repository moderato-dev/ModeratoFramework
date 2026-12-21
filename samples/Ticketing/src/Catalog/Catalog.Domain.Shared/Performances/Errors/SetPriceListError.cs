using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

public union SetPriceListError(
    PerformanceErrors.NotFound,
    StaleVersionError,
    PerformanceErrors.DuplicatePrice,
    PerformanceErrors.NotDraft,
    PerformanceErrors.UnknownZone,
    ConcurrencyConflictError)
{
    public static implicit operator SetPriceListError(SetPriceListRuleError error) => error switch
    {
        PerformanceErrors.NotDraft e => e,
        PerformanceErrors.UnknownZone e => e,
    };
}
