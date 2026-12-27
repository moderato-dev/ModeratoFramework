using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Venues;
using Catalog.Domain.Shared.Venues;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Catalog.Application.Venues;

public sealed class RenameVenueHandler(
    IUnitAccess access,
    IUnitRepository<Venue> venues
)
{
    public async Task<Result<RenameUnitError>> HandleAsync(
        UnitId venueId,
        RenameVenueRequest request,
        CancellationToken cancellationToken)
    {
        // Only the venues the caller manages exist for them; others answer 404.
        var visible = await access.GetAsync(CatalogPermissions.VenuesManage, cancellationToken);
        if (!visible.Contains(venueId) || await venues.GetAsync(venueId, cancellationToken) is not { } venue)
            return new UnitNotFoundError(venueId);

        if (await venues.SlugExistsBesideAsync(venue, request.Slug, cancellationToken))
            return new UnitSlugTakenError(request.Slug);

        var renamed = venue.Rename(request.Slug, request.Name);
        if (renamed.IsFailure)
            return renamed.Failure;

        var saved = await venues.SaveAsync(venue, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
