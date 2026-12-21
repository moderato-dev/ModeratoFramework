namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The rules of completing a performance.</summary>
public union CompletePerformanceRuleError(PerformanceErrors.NotOnSale, PerformanceErrors.NotEnded);
