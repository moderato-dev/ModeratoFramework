using Banking.Application.Contracts;
using Banking.Domain.Shared.Branches;
using Moderato.Contracts;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.Application.Branches;

public sealed record RestoreBranchCommand(UnitId BranchId);

public sealed class RestoreBranchHandler(
    IUnitAccess access,
    IUnitRepository<Branch> branches
) : ICommandHandler<RestoreBranchCommand, Result<ChangeUnitStatusError>>
{
    public async Task<Result<ChangeUnitStatusError>> HandleAsync(
        RestoreBranchCommand command,
        CancellationToken cancellationToken)
    {
        var visible = await access.GetAsync(BankingPermissions.BranchesManage, cancellationToken);
        if (!visible.Contains(command.BranchId)
            || await branches.GetAsync(command.BranchId, cancellationToken) is not { } branch)
            return new UnitNotFoundError(command.BranchId);

        var restored = branch.Restore();
        if (restored.IsFailure)
            return restored.Failure;

        var saved = await branches.SaveAsync(branch, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
