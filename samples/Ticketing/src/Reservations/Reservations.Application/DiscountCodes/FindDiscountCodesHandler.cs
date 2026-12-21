using Moderato.Contracts;
using Reservations.Application.Contracts.DiscountCodes;

namespace Reservations.Application.DiscountCodes;

public sealed class FindDiscountCodesHandler(
    IDiscountCodeReadStore readStore
)
{
    public Task<PagedResult<DiscountCodeListItem>> HandleAsync(
        FindDiscountCodesQuery query,
        CancellationToken cancellationToken) =>
        readStore.FindAsync(query, cancellationToken);
}
