using Banking.Application.Contracts;
using Banking.Application.Contracts.Branches;
using Banking.Domain.Shared.Branches;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.Application.Branches;

// <snippet:create-unit>
public sealed class CreateBranchHandler(
    IUnitAccess access,
    IUnitRepository<Region> regions,
    IUnitRepository<Branch> branches,
    TimeProvider time
)
{
    public async Task<Result<CreateBranchResponse, CreateUnitError>> HandleAsync(
        UnitId regionId,
        CreateBranchRequest request,
        CancellationToken cancellationToken)
    {
        // The repository checks no permission: the use case does, on the parent.
        var visible = await access.GetAsync(BankingPermissions.BranchesCreate, cancellationToken);
        if (!visible.Contains(regionId) || await regions.GetAsync(regionId, cancellationToken) is not { } region)
            return new UnitNotFoundError(regionId);

        if (await branches.SlugExistsBelowAsync(regionId, request.Slug, cancellationToken))
            return new UnitSlugTakenError(request.Slug);

        var branch = Branch.Create(region, request.Slug, request.Name, time);
        if (branch.IsFailure)
            return branch.Failure;

        var added = await branches.AddAsync(branch.Value, cancellationToken);
        if (added.IsFailure)
            return added.Failure;

        return new CreateBranchResponse { BranchId = branch.Value.Id };
    }
}
// </snippet:create-unit>
