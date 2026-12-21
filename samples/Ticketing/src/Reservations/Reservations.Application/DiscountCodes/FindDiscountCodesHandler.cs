using Moderato.Contracts;
using Reservations.Application.Contracts.DiscountCodes;

namespace Reservations.Application.DiscountCodes;

/// <summary>FindDiscountCodes: a page of the tenant's discount codes.</summary>
/// <param name="readStore">The read store.</param>
public sealed class FindDiscountCodesHandler(
    IDiscountCodeReadStore readStore
)
{
    /// <summary>Reads a page.</summary>
    /// <param name="query">Filters and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    public Task<PagedResult<DiscountCodeListItem>> HandleAsync(
        FindDiscountCodesQuery query,
        CancellationToken cancellationToken) =>
        readStore.FindAsync(query, cancellationToken);
}
