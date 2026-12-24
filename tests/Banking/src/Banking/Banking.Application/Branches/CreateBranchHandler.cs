using Banking.Application.Contracts;
using Banking.Application.Contracts.Branches;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.Application.Branches;

// <snippet:create-unit>
public sealed class CreateBranchHandler(
    IUnitAccess access,
    IUnits units
)
{
    public async Task<Result<CreateBranchResponse, CreateUnitError>> HandleAsync(
        UnitId regionId,
        CreateBranchRequest request,
        CancellationToken cancellationToken)
    {
        // IUnits checks no permission: the use case does, on the parent.
        var visible = await access.GetAsync(BankingPermissions.BranchesCreate, cancellationToken);
        if (!visible.Contains(regionId))
            return (CreateUnitError)new UnitNotFoundError(regionId);

        var branch = new Branch
        {
            Id = UnitId.From(Guid.CreateVersion7()),
            ParentId = regionId,
            Slug = request.Slug,
            Name = request.Name,
        };
        var created = await units.CreateAsync(branch, cancellationToken);
        if (created.IsFailure)
            return created.Error;

        return new CreateBranchResponse { BranchId = branch.Id };
    }
}
// </snippet:create-unit>
