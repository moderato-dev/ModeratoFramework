using Moderato.Results;

namespace Catalog.Domain.Shared.Performances;

/// <summary>The performance has started (or would start in the past): it can no longer be scheduled there, put on sale or cancelled (422).</summary>
public sealed record PerformanceStartNotInFutureError() : DomainError("performances.start-not-in-future");
