using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

public union ChangePerformanceError(
    PerformanceErrors.NotFound,
    PerformanceErrors.InvalidTitle,
    PerformanceErrors.InvalidTimes,
    PerformanceErrors.Closed,
    PerformanceErrors.NotDraft,
    PerformanceErrors.StartNotInFuture,
    PerformanceErrors.Overlaps,
    ConcurrencyConflictError)
{
    public static implicit operator ChangePerformanceError(ReschedulePerformanceRuleError error) => error switch
    {
        PerformanceErrors.NotDraft e => e,
        PerformanceErrors.StartNotInFuture e => e,
        PerformanceErrors.Overlaps e => e,
    };
}
