namespace Catalog.Domain.Shared.Performances.Errors;

public union SchedulePerformanceRuleError(PerformanceErrors.StartNotInFuture, PerformanceErrors.Overlaps);
