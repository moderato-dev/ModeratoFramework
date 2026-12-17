namespace Catalog.Domain.Shared.Performances;

/// <summary>The rules of putting a performance on sale.</summary>
public union PutPerformanceOnSaleRuleError(PerformanceNotDraftError, PerformanceStartNotInFutureError, PriceListIncompleteError);
