namespace Catalog.Domain.Shared.Performances;

/// <summary>The rules of setting a price list.</summary>
public union SetPriceListRuleError(PerformanceNotDraftError, UnknownZoneError);
