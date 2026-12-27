using Catalog.Application.Contracts.Venues;
using Catalog.Domain.Shared.Venues;
using Moderato.Results;
using Moderato.Units.Abstractions;

namespace Catalog.Application.Venues;

public sealed class CreateVenueHandler(
    IUnitRepository<Venue> venues,
    TimeProvider time
)
{
    // The endpoint asks the permission on the tenant: a venue has no parent unit.
    public async Task<Result<CreateVenueResponse, CreateUnitError>> HandleAsync(
        CreateVenueRequest request,
        CancellationToken cancellationToken)
    {
        if (await venues.SlugExistsAsync(request.Slug, cancellationToken))
            return new UnitSlugTakenError(request.Slug);

        var venue = Venue.Create(request.Slug, request.Name, time);
        if (venue.IsFailure)
            return venue.Failure;

        var added = await venues.AddAsync(venue.Value, cancellationToken);
        if (added.IsFailure)
            return added.Failure;

        return new CreateVenueResponse { VenueId = venue.Value.Id };
    }
}
