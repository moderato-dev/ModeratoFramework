using Banking.Application.Contracts;
using Banking.Domain.Shared.Branches;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.Application.Branches;

public sealed class RestoreBranchHandler(
    IUnitAccess access,
    IUnitRepository<Branch> branches
)
{
    public async Task<Result<ChangeUnitStatusError>> HandleAsync(UnitId branchId, CancellationToken cancellationToken)
    {
        var visible = await access.GetAsync(BankingPermissions.BranchesManage, cancellationToken);
        if (!visible.Contains(branchId) || await branches.GetAsync(branchId, cancellationToken) is not { } branch)
            return new UnitNotFoundError(branchId);

        var restored = branch.Restore();
        if (restored.IsFailure)
            return restored.Failure;

        var saved = await branches.SaveAsync(branch, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
