using Banking.Application.Contracts;
using Banking.Application.Contracts.Branches;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.Application.Branches;

public sealed class RenameBranchHandler(
    IUnitAccess access,
    IUnits units
)
{
    public async Task<Result<RenameUnitError>> HandleAsync(
        UnitId branchId,
        RenameBranchRequest request,
        CancellationToken cancellationToken)
    {
        var visible = await access.GetAsync(BankingPermissions.BranchesManage, cancellationToken);
        if (!visible.Contains(branchId))
            return (RenameUnitError)new UnitNotFoundError(branchId);

        return await units.RenameAsync(branchId, request.Slug, request.Name, cancellationToken);
    }
}
