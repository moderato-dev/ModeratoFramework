using Moderato.Results;
using Moderato.Units.Primitives;

namespace Catalog.Domain.Shared.Venues;

// The one unit type of Ticketing: the admins of a venue see only its own members, roles and settings.
public sealed class Venue : Unit
{
    private Venue(UnitId id, UnitSlug slug, string name)
        : base(id, slug, name)
    {
    }

    public static Result<Venue, InvalidUnitNameError> Create(UnitSlug slug, string name, TimeProvider time)
    {
        if (!IsValidName(name))
            return new InvalidUnitNameError();

        return new Venue(UnitId.New(time), slug, name.Trim());
    }
}
