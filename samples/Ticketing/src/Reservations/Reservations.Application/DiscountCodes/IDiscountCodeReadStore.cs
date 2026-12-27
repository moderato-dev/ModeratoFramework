using Moderato.Contracts;
using Reservations.Application.Contracts.DiscountCodes.Queries;
using Reservations.Application.Contracts.DiscountCodes.Responses;

namespace Reservations.Application.DiscountCodes;

public interface IDiscountCodeReadStore
{
    Task<PagedResult<DiscountCodeListItem>> FindAsync(
        FindDiscountCodesQuery query,
        CancellationToken cancellationToken);
}
