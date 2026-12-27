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

namespace Catalog.Api.Halls;

public sealed class GetHallEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/halls/{hallId}",
            (
                [FromRoute] HallId hallId,
                [FromServices] GetHallHandler handler,
                HttpContext context,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(new GetHallQuery(hallId), cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetHall")
           .WithSummary("Reads a hall with its seating; ETag = version (304 on If-None-Match, headers only on HEAD).")
           .RequireAuthorization(CatalogPermissions.Read)
           .Produces<HallResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
