using Catalog.Application.Contracts.Performances.Queries;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed class GetPriceListHandler(
    IPerformanceRepository performances
) : IQueryHandler<GetPriceListQuery, Result<PerformancePriceList, PerformanceErrors.NotFound>>
{
    public async Task<Result<PerformancePriceList, PerformanceErrors.NotFound>> HandleAsync(
        GetPriceListQuery query,
        CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(query.PerformanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(query.PerformanceId);

        return performance.ToPriceList();
    }
}
