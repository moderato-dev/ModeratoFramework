using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>Why ChangePerformance (JSON Patch of title and times) fails.</summary>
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
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator ChangePerformanceError(ReschedulePerformanceRuleError error) => error switch
    {
        PerformanceErrors.NotDraft e => e,
        PerformanceErrors.StartNotInFuture e => e,
        PerformanceErrors.Overlaps e => e,
    };
}
