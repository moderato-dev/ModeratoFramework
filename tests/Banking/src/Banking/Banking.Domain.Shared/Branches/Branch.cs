using Banking.Domain.Shared.Branches.Errors;
using Moderato.Results;
using Moderato.Units.Primitives;

namespace Banking.Domain.Shared.Branches;

// <snippet:unit-type>
public sealed class Branch : Unit<Region>
{
    private Branch(UnitId id, UnitId parentId, UnitSlug slug, string name)
        : base(id, parentId, slug, name)
    {
    }

    public static Result<Branch, CreateBranchRuleError> Create(
        Region region,
        UnitSlug slug,
        string name,
        TimeProvider time)
    {
        if (region.IsArchived)
            return new UnitArchivedError(region.Id);

        if (!IsValidName(name))
            return new InvalidUnitNameError();

        return new Branch(UnitId.New(time), region.Id, slug, name.Trim());
    }
}
// </snippet:unit-type>
