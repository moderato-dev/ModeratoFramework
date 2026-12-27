using Banking.Application.Contracts.SafeDepositBoxes.Responses;
using Banking.Application.Contracts;
using Moderato.Contracts;
using Moderato.Units.Abstractions;

namespace Banking.Application.SafeDepositBoxes;

// <snippet:units-visible>
public sealed record BoxesInRegionQuery(PageRequest Page) : IQuery<PagedResult<BoxListItem>>;

public sealed class BoxesInRegionHandler(
    IUnitAccess access,
    IBoxesInRegionReadStore store
) : IQueryHandler<BoxesInRegionQuery, PagedResult<BoxListItem>>
{
    public async Task<PagedResult<BoxListItem>> HandleAsync(
        BoxesInRegionQuery query,
        CancellationToken cancellationToken)
    {
        // The branches where a role gives this permission: on the branch, on its region, or for the whole tenant.
        var visible = await access.GetAsync(BankingPermissions.BoxesRead, cancellationToken);
        return await store.ListAsync(visible, query.Page, cancellationToken);
    }
}
// </snippet:units-visible>
