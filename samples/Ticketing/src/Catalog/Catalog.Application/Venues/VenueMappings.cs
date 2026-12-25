using Catalog.Application.Contracts.Venues;
using Moderato.Units.Primitives;

namespace Catalog.Application.Venues;

public static class VenueMappings
{
    public static Venue ToVenue(this CreateVenueRequest request, UnitId id) => new()
    {
        Id = id,
        Slug = request.Slug,
        Name = request.Name,
    };
}
