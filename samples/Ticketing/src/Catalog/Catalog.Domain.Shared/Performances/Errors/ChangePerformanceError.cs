using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>Why ChangePerformance (JSON Patch of title and times) fails.</summary>
public union ChangePerformanceError(
    PerformanceNotFoundError, InvalidPerformanceTitleError, InvalidPerformanceTimesError, PerformanceClosedError, PerformanceNotDraftError,
    PerformanceStartNotInFutureError, PerformanceOverlapsError, ConcurrencyConflictError)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator ChangePerformanceError(ReschedulePerformanceRuleError error) => error switch
    {
        PerformanceNotDraftError e => e,
        PerformanceStartNotInFutureError e => e,
        PerformanceOverlapsError e => e,
    };
}
