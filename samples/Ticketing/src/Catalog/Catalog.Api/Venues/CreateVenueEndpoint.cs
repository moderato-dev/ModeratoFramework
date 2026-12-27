using Catalog.Application.Contracts.Venues.Requests;
using Catalog.Application.Contracts.Venues.Responses;
using Catalog.Application.Contracts;
using Catalog.Application.Venues;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Idempotency.AspNetCore;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Catalog.Api.Venues;

public sealed class CreateVenueEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/venues",
            ([FromBody] CreateVenueRequest request, [FromServices] CreateVenueHandler handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToResult(
                    ok => TypedResults.Created((string?)null, ok),
                    error => error switch
                    {
                        InvalidUnitNameError e => Problems.Validation(e, nameof(CreateVenueRequest.Name)),
                        UnitSlugTakenError e => Problems.From(e, nameof(CreateVenueRequest.Slug)),
                        _ => Problems.From(error),
                    }))
           .WithName("CreateVenue")
           .WithSummary("Opens a venue.")
           .RequireAuthorization(CatalogPermissions.VenuesCreate)   // on the tenant
           .RequireIdempotencyKey()
           .Audited("audit.venues.created")
           .Produces<CreateVenueResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);
}
