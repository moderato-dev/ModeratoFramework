namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The rules of scheduling (and moving) a performance in its hall.</summary>
public union SchedulePerformanceRuleError(PerformanceStartNotInFutureError, PerformanceOverlapsError);
