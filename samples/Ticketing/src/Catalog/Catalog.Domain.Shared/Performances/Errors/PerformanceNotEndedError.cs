using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The performance has not ended yet, so it cannot be completed.</summary>
public sealed record PerformanceNotEndedError() : RuleViolationError("performances.not-ended");
