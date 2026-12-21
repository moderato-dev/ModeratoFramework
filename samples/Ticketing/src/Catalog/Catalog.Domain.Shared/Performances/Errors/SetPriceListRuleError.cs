namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The rules of setting a price list.</summary>
public union SetPriceListRuleError(PerformanceErrors.NotDraft, PerformanceErrors.UnknownZone);
