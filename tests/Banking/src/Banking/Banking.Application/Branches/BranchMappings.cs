using Banking.Application.Contracts.Branches;
using Moderato.Units.Primitives;

namespace Banking.Application.Branches;

public static class BranchMappings
{
    public static Branch ToBranch(this CreateBranchRequest request, UnitId id, UnitId regionId) => new()
    {
        Id = id,
        ParentId = regionId,
        Slug = request.Slug,
        Name = request.Name,
    };
}
