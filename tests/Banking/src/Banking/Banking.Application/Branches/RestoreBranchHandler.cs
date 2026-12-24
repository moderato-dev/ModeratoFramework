using Banking.Application.Contracts;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.Application.Branches;

public sealed class RestoreBranchHandler(
    IUnitAccess access,
    IUnits units
)
{
    public async Task<Result<ChangeUnitStatusError>> HandleAsync(UnitId branchId, CancellationToken cancellationToken)
    {
        var visible = await access.GetAsync(BankingPermissions.BranchesManage, cancellationToken);
        if (!visible.Contains(branchId))
            return (ChangeUnitStatusError)new UnitNotFoundError(branchId);

        return await units.RestoreAsync(branchId, cancellationToken);
    }
}
