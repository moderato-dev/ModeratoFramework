using Catalog.Application.Contracts.Performances.Queries;
using Catalog.Domain.Shared.Performances;
using Moderato.Contracts;

namespace Catalog.Application.Performances;

public sealed class GetTitlesHandler(
    IPerformanceReadStore readStore
) : IQueryHandler<GetTitlesQuery, IReadOnlyDictionary<PerformanceId, string>>
{
    public Task<IReadOnlyDictionary<PerformanceId, string>> HandleAsync(
        GetTitlesQuery query,
        CancellationToken cancellationToken) =>
        readStore.GetTitlesAsync(query.PerformanceIds, cancellationToken);
}
