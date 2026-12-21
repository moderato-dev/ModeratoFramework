using Catalog.Domain.Shared.Halls.Errors;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>
/// Why SchedulePerformance fails. A new performance cannot conflict: no <c>ConcurrencyConflictError</c>.
/// </summary>
public union SchedulePerformanceError(
    PerformanceErrors.InvalidTitle,
    PerformanceErrors.InvalidTimes,
    HallErrors.Unknown,
    PerformanceErrors.StartNotInFuture,
    PerformanceErrors.Overlaps)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator SchedulePerformanceError(SchedulePerformanceRuleError error) => error switch
    {
        PerformanceErrors.StartNotInFuture e => e,
        PerformanceErrors.Overlaps e => e,
    };
}
