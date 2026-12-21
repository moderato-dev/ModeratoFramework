namespace Catalog.Domain.Shared.Performances.Errors;

public union CancelPerformanceRuleError(PerformanceErrors.Closed, PerformanceErrors.StartNotInFuture);
