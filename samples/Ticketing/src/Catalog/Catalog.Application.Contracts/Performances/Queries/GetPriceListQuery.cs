using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Application.Contracts.Performances.Queries;

/// <summary>A performance's price list and state. Another tenant's performance is not found.</summary>
/// <param name="PerformanceId">The performance.</param>
public sealed record GetPriceListQuery(
    PerformanceId PerformanceId
) : IQuery<Result<PerformancePriceList, PerformanceErrors.NotFound>>;
