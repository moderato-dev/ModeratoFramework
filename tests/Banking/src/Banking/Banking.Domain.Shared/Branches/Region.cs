using Moderato.Results;
using Moderato.Units.Primitives;

namespace Banking.Domain.Shared.Branches;

public sealed class Region : Unit
{
    private Region(UnitId id, UnitSlug slug, string name)
        : base(id, slug, name)
    {
    }

    public static Result<Region, InvalidUnitNameError> Create(UnitSlug slug, string name, TimeProvider time)
    {
        if (!IsValidName(name))
            return new InvalidUnitNameError();

        return new Region(UnitId.New(time), slug, name.Trim());
    }
}
