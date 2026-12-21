using Moderato.Contracts;
using Reservations.Application.Contracts.DiscountCodes;

namespace Reservations.Application.DiscountCodes;

public interface IDiscountCodeReadStore
{
    Task<PagedResult<DiscountCodeListItem>> FindAsync(
        FindDiscountCodesQuery query,
        CancellationToken cancellationToken);
}
