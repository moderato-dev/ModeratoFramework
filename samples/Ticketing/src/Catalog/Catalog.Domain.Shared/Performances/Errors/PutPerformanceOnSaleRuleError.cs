namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The rules of putting a performance on sale.</summary>
public union PutPerformanceOnSaleRuleError(
    PerformanceErrors.NotDraft,
    PerformanceErrors.StartNotInFuture,
    PerformanceErrors.PriceListIncomplete);
