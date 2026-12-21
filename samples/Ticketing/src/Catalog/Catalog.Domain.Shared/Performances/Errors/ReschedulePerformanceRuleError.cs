namespace Catalog.Domain.Shared.Performances.Errors;

public union ReschedulePerformanceRuleError(
    PerformanceErrors.NotDraft,
    PerformanceErrors.StartNotInFuture,
    PerformanceErrors.Overlaps);
