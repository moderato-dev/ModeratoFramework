using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed record GetPerformancePatchQuery(
    PerformanceId PerformanceId
) : IQuery<Result<PerformancePatchModel, PerformanceErrors.NotFound>>;

public sealed class GetPerformancePatchHandler(
    IPerformanceRepository performances
) : IQueryHandler<GetPerformancePatchQuery, Result<PerformancePatchModel, PerformanceErrors.NotFound>>
{
    public async Task<Result<PerformancePatchModel, PerformanceErrors.NotFound>> HandleAsync(
        GetPerformancePatchQuery query,
        CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(query.PerformanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(query.PerformanceId);

        return new PerformancePatchModel(performance.ToPatch(), performance.Version);
    }
}
