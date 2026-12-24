using Banking.Application.Contracts;
using Banking.Application.Contracts.SafeDepositBoxes;
using Moderato.Contracts;
using Moderato.Units.Abstractions;

namespace Banking.Application.SafeDepositBoxes;

// <snippet:units-visible>
public sealed class BoxesInRegionHandler(
    IUnitAccess access,
    IBoxesInRegionReadStore store
)
{
    public async Task<PagedResult<BoxListItem>> HandleAsync(PageRequest page, CancellationToken cancellationToken)
    {
        // The branches where a role gives this permission: on the branch, on its region, or for the whole tenant.
        var visible = await access.GetAsync(BankingPermissions.BoxesRead, cancellationToken);
        return await store.ListAsync(visible, page, cancellationToken);
    }
}
// </snippet:units-visible>
