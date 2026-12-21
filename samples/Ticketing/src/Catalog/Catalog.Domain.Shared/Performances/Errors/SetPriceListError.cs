using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>Why SetPriceList fails.</summary>
public union SetPriceListError(
    PerformanceErrors.NotFound,
    StaleVersionError,
    PerformanceErrors.DuplicatePrice,
    PerformanceErrors.NotDraft,
    PerformanceErrors.UnknownZone,
    ConcurrencyConflictError)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator SetPriceListError(SetPriceListRuleError error) => error switch
    {
        PerformanceErrors.NotDraft e => e,
        PerformanceErrors.UnknownZone e => e,
    };
}
