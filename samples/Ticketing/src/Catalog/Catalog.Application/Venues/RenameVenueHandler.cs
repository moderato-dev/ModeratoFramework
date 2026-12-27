using Catalog.Application.Contracts.Venues.Requests;
using Catalog.Application.Contracts;
using Catalog.Domain.Shared.Venues;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Catalog.Application.Venues;

public sealed record RenameVenueCommand(UnitId VenueId, RenameVenueRequest Request);

public sealed class RenameVenueHandler(
    IUnitAccess access,
    IUnitRepository<Venue> venues,
    IAuditScopeFactory audits
) : ICommandHandler<RenameVenueCommand, Result<RenameUnitError>>
{
    public async Task<Result<RenameUnitError>> HandleAsync(
        RenameVenueCommand command,
        CancellationToken cancellationToken)
    {
        // Only the venues the caller manages exist for them; others answer 404.
        var visible = await access.GetAsync(CatalogPermissions.VenuesManage, cancellationToken);
        if (!visible.Contains(command.VenueId)
            || await venues.GetAsync(command.VenueId, cancellationToken) is not { } venue)
            return new UnitNotFoundError(command.VenueId);

        if (await venues.SlugExistsBesideAsync(venue, command.Request.Slug, cancellationToken))
            return new UnitSlugTakenError(command.Request.Slug);

        var renamed = venue.Rename(command.Request.Slug, command.Request.Name);
        if (renamed.IsFailure)
            return renamed.Failure;

        using var audit = audits.Begin("audit.venues.renamed", ("venueName", venue.Name));

        var saved = await venues.SaveAsync(venue, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
