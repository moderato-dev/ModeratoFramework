using Moderato.Contracts;
using Reservations.Application.Contracts.DiscountCodes.Queries;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Application.Seatings;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.DiscountCodes;

public sealed class FindDiscountCodesHandler(
    IDiscountCodeReadStore readStore,
    CatalogTitles catalogTitles
) : IQueryHandler<FindDiscountCodesQuery, PagedResult<DiscountCodeListItem>>
{
    public async Task<PagedResult<DiscountCodeListItem>> HandleAsync(
        FindDiscountCodesQuery query,
        CancellationToken cancellationToken)
    {
        var page = await readStore.FindAsync(query, cancellationToken);
        var titles = await catalogTitles.GetAsync(
            page.Items.Select(c => c.PerformanceId).OfType<PerformanceId>(),
            cancellationToken);
        return page.WithTitles(titles);
    }
}
