using Catalog.Application.Contracts.Performances.Queries;
using Moderato.Contracts;
using Reservations.Domain.Shared.Seatings;
using CatalogPerformanceId = Catalog.Domain.Shared.Performances.PerformanceId;

namespace Reservations.Application.Seatings;

public sealed class CatalogTitles(
    IQueryHandler<GetTitlesQuery, IReadOnlyDictionary<CatalogPerformanceId, string>> catalogTitles
)
{
    public async Task<IReadOnlyDictionary<PerformanceId, string>> GetAsync(
        IEnumerable<PerformanceId> performanceIds,
        CancellationToken cancellationToken)
    {
        var ids = performanceIds.Distinct().Select(id => new CatalogPerformanceId(id.Value)).ToList();
        if (ids.Count == 0)
            return new Dictionary<PerformanceId, string>();

        var titles = await catalogTitles.HandleAsync(new GetTitlesQuery(ids), cancellationToken);
        return titles.ToDictionary(title => new PerformanceId(title.Key.Value), title => title.Value);
    }
}
