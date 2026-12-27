using Catalog.Application.Contracts.Venues.Requests;
using Catalog.Application.Venues;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Catalog.Api.Venues;

public sealed class RenameVenueEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/venues/{venueId}",
            ([FromRoute] UnitId venueId, [FromBody] RenameVenueRequest request,
             [FromServices] RenameVenueHandler handler, CancellationToken cancellationToken) =>
                handler.HandleAsync(new RenameVenueCommand(venueId, request), cancellationToken).ToNoContent(
                    error => error switch
                    {
                        InvalidUnitNameError e => Problems.Validation(e, nameof(RenameVenueRequest.Name)),
                        UnitSlugTakenError e => Problems.From(e, nameof(RenameVenueRequest.Slug)),
                        _ => Problems.From(error),
                    }))
           .WithName("RenameVenue")
           .WithSummary("Changes the name and the slug of a venue.")
           .RequireAuthorization()   // the handler asks the permission on the venue
           .Audited("audit.venues.renamed")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
