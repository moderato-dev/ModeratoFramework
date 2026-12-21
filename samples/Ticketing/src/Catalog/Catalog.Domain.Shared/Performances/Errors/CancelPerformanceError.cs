using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

public union CancelPerformanceError(
    PerformanceErrors.NotFound,
    PerformanceErrors.Closed,
    PerformanceErrors.StartNotInFuture,
    ConcurrencyConflictError)
{
    public static implicit operator CancelPerformanceError(CancelPerformanceRuleError error) => error switch
    {
        PerformanceErrors.Closed e => e,
        PerformanceErrors.StartNotInFuture e => e,
    };
}
