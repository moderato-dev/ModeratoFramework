using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>No such performance for the caller: another tenant's performance does not exist either.</summary>
/// <param name="PerformanceId">The performance asked for.</param>
public sealed record PerformanceNotFoundError(PerformanceId PerformanceId) : NotFoundError("performances.not-found");
