using Banking.Application.Contracts.Branches.Requests;
using Banking.Application.Contracts;
using Banking.Domain.Shared.Branches;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.Application.Branches;

public sealed record RenameBranchCommand(UnitId BranchId, RenameBranchRequest Request);

public sealed class RenameBranchHandler(
    IUnitAccess access,
    IUnitRepository<Branch> branches,
    IAuditScopeFactory audits
) : ICommandHandler<RenameBranchCommand, Result<RenameUnitError>>
{
    public async Task<Result<RenameUnitError>> HandleAsync(
        RenameBranchCommand command,
        CancellationToken cancellationToken)
    {
        var visible = await access.GetAsync(BankingPermissions.BranchesManage, cancellationToken);
        if (!visible.Contains(command.BranchId)
            || await branches.GetAsync(command.BranchId, cancellationToken) is not { } branch)
            return new UnitNotFoundError(command.BranchId);

        if (await branches.SlugExistsBesideAsync(branch, command.Request.Slug, cancellationToken))
            return new UnitSlugTakenError(command.Request.Slug);

        var renamed = branch.Rename(command.Request.Slug, command.Request.Name);
        if (renamed.IsFailure)
            return renamed.Failure;

        using var audit = audits.Begin("audit.branches.renamed", ("branchName", branch.Name));

        var saved = await branches.SaveAsync(branch, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
