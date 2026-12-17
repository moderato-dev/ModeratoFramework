using Reservations.Application.Contracts.DiscountCodes;
using Moderato.Contracts;

namespace Reservations.Application.DiscountCodes.FindDiscountCodes;

/// <summary>Discount code lookups for the back office (implemented in the database project).</summary>
public interface IDiscountCodeReadStore
{
    /// <summary>A page of discount codes, by code, then ID.</summary>
    /// <param name="query">Filters and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    Task<PagedResult<DiscountCodeListItem>> FindAsync(FindDiscountCodesQuery query, CancellationToken cancellationToken);
}
