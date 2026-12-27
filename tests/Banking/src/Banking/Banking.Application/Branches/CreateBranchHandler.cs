using Banking.Application.Contracts.Branches.Requests;
using Banking.Application.Contracts.Branches.Responses;
using Banking.Application.Contracts;
using Banking.Domain.Shared.Branches;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.Application.Branches;

// <snippet:create-unit>
public sealed record CreateBranchCommand(UnitId RegionId, CreateBranchRequest Request);

public sealed class CreateBranchHandler(
    IUnitAccess access,
    IUnitRepository<Region> regions,
    IUnitRepository<Branch> branches,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<CreateBranchCommand, Result<CreateBranchResponse, CreateUnitError>>
{
    public async Task<Result<CreateBranchResponse, CreateUnitError>> HandleAsync(
        CreateBranchCommand command,
        CancellationToken cancellationToken)
    {
        // The repository checks no permission: the use case does, on the parent.
        var visible = await access.GetAsync(BankingPermissions.BranchesCreate, cancellationToken);
        if (!visible.Contains(command.RegionId)
            || await regions.GetAsync(command.RegionId, cancellationToken) is not { } region)
            return new UnitNotFoundError(command.RegionId);

        if (await branches.SlugExistsBelowAsync(command.RegionId, command.Request.Slug, cancellationToken))
            return new UnitSlugTakenError(command.Request.Slug);

        var branch = Branch.Create(region, command.Request.Slug, command.Request.Name, time);
        if (branch.IsFailure)
            return branch.Failure;

        using var audit = audits.Begin("audit.branches.created", ("branchName", branch.Value.Name));

        var added = await branches.AddAsync(branch.Value, cancellationToken);
        if (added.IsFailure)
            return added.Failure;

        return new CreateBranchResponse { BranchId = branch.Value.Id };
    }
}
// </snippet:create-unit>
