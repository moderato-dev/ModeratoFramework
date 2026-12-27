using Banking.Application.Contracts;
using Banking.Application.Contracts.Branches;
using Banking.Domain.Shared.Branches;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.Application.Branches;

public sealed class RenameBranchHandler(
    IUnitAccess access,
    IUnitRepository<Branch> branches
)
{
    public async Task<Result<RenameUnitError>> HandleAsync(
        UnitId branchId,
        RenameBranchRequest request,
        CancellationToken cancellationToken)
    {
        var visible = await access.GetAsync(BankingPermissions.BranchesManage, cancellationToken);
        if (!visible.Contains(branchId) || await branches.GetAsync(branchId, cancellationToken) is not { } branch)
            return new UnitNotFoundError(branchId);

        if (await branches.SlugExistsBesideAsync(branch, request.Slug, cancellationToken))
            return new UnitSlugTakenError(request.Slug);

        var renamed = branch.Rename(request.Slug, request.Name);
        if (renamed.IsFailure)
            return renamed.Failure;

        var saved = await branches.SaveAsync(branch, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
