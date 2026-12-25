using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Venues;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Catalog.Application.Venues;

public sealed class RenameVenueHandler(
    IUnitAccess access,
    IUnits units
)
{
    public async Task<Result<RenameUnitError>> HandleAsync(
        UnitId venueId,
        RenameVenueRequest request,
        CancellationToken cancellationToken)
    {
        // Only the venues the caller manages exist for them; others answer 404.
        var visible = await access.GetAsync(CatalogPermissions.VenuesManage, cancellationToken);
        if (!visible.Contains(venueId))
            return (RenameUnitError)new UnitNotFoundError(venueId);

        return await units.RenameAsync(venueId, request.Slug, request.Name, cancellationToken);
    }
}
