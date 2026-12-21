namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The rules of moving a performance to other times.</summary>
public union ReschedulePerformanceRuleError(PerformanceNotDraftError, PerformanceStartNotInFutureError, PerformanceOverlapsError);
