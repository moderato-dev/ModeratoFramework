using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The performance has started (or would start in the past): it can no longer be scheduled there, put on sale or cancelled.</summary>
public sealed record PerformanceStartNotInFutureError() : RuleViolationError("performances.start-not-in-future");
