using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed record GetPerformanceQuery(
    PerformanceId PerformanceId
) : IQuery<Result<PerformanceResponse, PerformanceErrors.NotFound>>;

public sealed class GetPerformanceHandler(
    IPerformanceRepository performances
) : IQueryHandler<GetPerformanceQuery, Result<PerformanceResponse, PerformanceErrors.NotFound>>
{
    public async Task<Result<PerformanceResponse, PerformanceErrors.NotFound>> HandleAsync(
        GetPerformanceQuery query,
        CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(query.PerformanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(query.PerformanceId);

        return performance.ToResponse();
    }
}
