using Catalog.Application.Contracts.Venues;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Catalog.Application.Venues;

public sealed class CreateVenueHandler(
    IUnits units,
    TimeProvider time
)
{
    // IUnits checks no permission: the endpoint asks it for the tenant (a venue has no parent unit).
    public async Task<Result<CreateVenueResponse, CreateUnitError>> HandleAsync(
        CreateVenueRequest request,
        CancellationToken cancellationToken)
    {
        var venue = request.ToVenue(UnitId.New(time));
        var created = await units.CreateAsync(venue, cancellationToken);
        if (created.IsFailure)
            return created.Failure;

        return new CreateVenueResponse { VenueId = venue.Id };
    }
}
