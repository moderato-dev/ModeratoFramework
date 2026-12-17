namespace Catalog.Domain.Shared.Performances;

/// <summary>The rules of cancelling a performance.</summary>
public union CancelPerformanceRuleError(PerformanceClosedError, PerformanceStartNotInFutureError);
