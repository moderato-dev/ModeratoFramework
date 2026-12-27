using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

public union SetPriceListError(
    PerformanceErrors.NotFound,
    StaleVersionError,
    PerformanceErrors.InvalidPrice,
    PerformanceErrors.DuplicatePrice,
    PerformanceErrors.NotDraft,
    PerformanceErrors.UnknownZone,
    ConcurrencyConflictError);
