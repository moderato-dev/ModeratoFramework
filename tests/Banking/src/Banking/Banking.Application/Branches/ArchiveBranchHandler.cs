using Banking.Application.Contracts;
using Banking.Domain.Shared.Branches;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.Application.Branches;

public sealed record ArchiveBranchCommand(UnitId BranchId);

public sealed class ArchiveBranchHandler(
    IUnitAccess access,
    IUnitRepository<Branch> branches,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<ArchiveBranchCommand, Result<ChangeUnitStatusError>>
{
    public async Task<Result<ChangeUnitStatusError>> HandleAsync(
        ArchiveBranchCommand command,
        CancellationToken cancellationToken)
    {
        var visible = await access.GetAsync(BankingPermissions.BranchesManage, cancellationToken);
        if (!visible.Contains(command.BranchId)
            || await branches.GetAsync(command.BranchId, cancellationToken) is not { } branch)
            return new UnitNotFoundError(command.BranchId);

        var archived = branch.Archive(time);
        if (archived.IsFailure)
            return archived.Failure;

        using var audit = audits.Begin("audit.branches.archived", ("branchName", branch.Name));

        var saved = await branches.SaveAsync(branch, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
