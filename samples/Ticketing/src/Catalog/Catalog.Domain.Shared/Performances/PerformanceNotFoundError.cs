using Moderato.Results;

namespace Catalog.Domain.Shared.Performances;

/// <summary>No such performance for the caller (404; another tenant's performance does not exist either).</summary>
/// <param name="PerformanceId">The performance asked for.</param>
public sealed record PerformanceNotFoundError(PerformanceId PerformanceId) : DomainError("performances.not-found");
