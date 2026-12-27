using Catalog.Application.Contracts.Halls.Requests;
using Catalog.Application.Contracts.Halls.Responses;
using Catalog.Application.Contracts;
using Catalog.Application.Halls;
using Catalog.Domain.Shared.Halls;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;

namespace Catalog.Api.Halls;

public sealed class ChangeHallLayoutEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/halls/{hallId}/layout",
            (
                [FromRoute] HallId hallId,
                [FromBody] ChangeHallLayoutRequest request,
                IfMatchVersion expected,
                [FromServices] ChangeHallLayoutHandler handler,
                HttpContext context,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(
                    new ChangeHallLayoutCommand(hallId, request, expected.Version),
                    cancellationToken).ToResult(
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
