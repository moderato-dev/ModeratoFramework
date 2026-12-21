namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The rules of cancelling a performance.</summary>
public union CancelPerformanceRuleError(PerformanceErrors.Closed, PerformanceErrors.StartNotInFuture);
