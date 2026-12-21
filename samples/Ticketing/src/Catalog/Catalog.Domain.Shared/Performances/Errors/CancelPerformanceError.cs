using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>Why CancelPerformance fails.</summary>
public union CancelPerformanceError(PerformanceNotFoundError, PerformanceClosedError, PerformanceStartNotInFutureError, ConcurrencyConflictError)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator CancelPerformanceError(CancelPerformanceRuleError error) => error switch
    {
        PerformanceClosedError e => e,
        PerformanceStartNotInFutureError e => e,
    };
}
