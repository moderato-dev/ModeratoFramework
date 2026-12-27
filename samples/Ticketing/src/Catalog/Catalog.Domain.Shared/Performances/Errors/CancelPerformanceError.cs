using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

public union CancelPerformanceError(
    PerformanceErrors.NotFound,
    PerformanceErrors.Closed,
    PerformanceErrors.StartNotInFuture,
    ConcurrencyConflictError);
