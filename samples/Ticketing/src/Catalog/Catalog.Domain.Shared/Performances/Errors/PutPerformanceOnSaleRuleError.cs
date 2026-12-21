namespace Catalog.Domain.Shared.Performances.Errors;

public union PutPerformanceOnSaleRuleError(
    PerformanceErrors.NotDraft,
    PerformanceErrors.StartNotInFuture,
    PerformanceErrors.PriceListIncomplete);
