using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Halls;
using Catalog.Domain.Shared.Halls;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Catalog.Api.Halls;

/// <summary><c>PUT /api/catalog/halls/{hallId}/layout</c> with <c>If-Match</c>: replaces the hall's seating.</summary>
public sealed class ChangeHallLayoutEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/halls/{hallId}/layout",
            (
                [FromRoute] HallId hallId,
                [FromBody] ChangeHallLayoutRequest request,
                IfMatchVersion expected,
                [FromServices] ChangeHallLayoutHandler handler,
                HttpContext context,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(hallId, request, expected.Version, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("ChangeHallLayout")
           .WithSummary("Replaces a hall's seating; not while performances are still to come in the hall.")
           .RequireAuthorization(CatalogPermissions.HallsManage)
           .RequireIfMatch()
           .Audited(
               "audit.halls.layout-changed",
               (ChangeHallLayoutRequest request) => new() { ["zones"] = request.Zones.Count })
           .Produces<HallResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
