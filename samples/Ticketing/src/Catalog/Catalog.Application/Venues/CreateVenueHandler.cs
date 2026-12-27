using Catalog.Application.Contracts.Venues.Requests;
using Catalog.Application.Contracts.Venues.Responses;
using Catalog.Domain.Shared.Venues;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;
using Moderato.Units.Abstractions;

namespace Catalog.Application.Venues;

public sealed class CreateVenueHandler(
    IUnitRepository<Venue> venues,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<CreateVenueRequest, Result<CreateVenueResponse, CreateUnitError>>
{
    // The endpoint asks the permission on the tenant: a venue has no parent unit.
    public async Task<Result<CreateVenueResponse, CreateUnitError>> HandleAsync(
        CreateVenueRequest command,
        CancellationToken cancellationToken)
    {
        if (await venues.SlugExistsAsync(command.Slug, cancellationToken))
            return new UnitSlugTakenError(command.Slug);

        var venue = Venue.Create(command.Slug, command.Name, time);
        if (venue.IsFailure)
            return venue.Failure;

        using var audit = audits.Begin("audit.venues.created", ("venueName", venue.Value.Name));

        var added = await venues.AddAsync(venue.Value, cancellationToken);
        if (added.IsFailure)
            return added.Failure;

        return new CreateVenueResponse { VenueId = venue.Value.Id };
    }
}
