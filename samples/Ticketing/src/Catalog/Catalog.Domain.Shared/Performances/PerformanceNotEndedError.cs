using Moderato.Results;

namespace Catalog.Domain.Shared.Performances;

/// <summary>The performance has not ended yet, so it cannot be completed.</summary>
public sealed record PerformanceNotEndedError() : DomainError("performances.not-ended");
