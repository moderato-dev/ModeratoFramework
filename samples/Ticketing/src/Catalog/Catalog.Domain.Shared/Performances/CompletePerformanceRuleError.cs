namespace Catalog.Domain.Shared.Performances;

/// <summary>The rules of completing a performance.</summary>
public union CompletePerformanceRuleError(PerformanceNotOnSaleError, PerformanceNotEndedError);
