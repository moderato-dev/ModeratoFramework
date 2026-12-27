using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

public union PutPerformanceOnSaleError(
    PerformanceErrors.NotFound,
    PerformanceErrors.NotDraft,
    PerformanceErrors.StartNotInFuture,
    PerformanceErrors.PriceListIncomplete,
    ConcurrencyConflictError);
