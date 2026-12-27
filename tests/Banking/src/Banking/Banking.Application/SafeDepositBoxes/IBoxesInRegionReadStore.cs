using Banking.Application.Contracts.SafeDepositBoxes.Responses;
using Moderato.Contracts;
using Moderato.Units.Abstractions;

namespace Banking.Application.SafeDepositBoxes;

public interface IBoxesInRegionReadStore
{
    Task<PagedResult<BoxListItem>> ListAsync(
        VisibleUnits visible,
        PageRequest page,
        CancellationToken cancellationToken);
}
