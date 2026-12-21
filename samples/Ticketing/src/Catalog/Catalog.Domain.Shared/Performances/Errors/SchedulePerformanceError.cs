using Catalog.Domain.Shared.Halls.Errors;

namespace Catalog.Domain.Shared.Performances.Errors;

public union SchedulePerformanceError(
    PerformanceErrors.InvalidTitle,
    PerformanceErrors.InvalidTimes,
    HallErrors.Unknown,
    PerformanceErrors.StartNotInFuture,
    PerformanceErrors.Overlaps)
{
    public static implicit operator SchedulePerformanceError(SchedulePerformanceRuleError error) => error switch
    {
        PerformanceErrors.StartNotInFuture e => e,
        PerformanceErrors.Overlaps e => e,
    };
}
