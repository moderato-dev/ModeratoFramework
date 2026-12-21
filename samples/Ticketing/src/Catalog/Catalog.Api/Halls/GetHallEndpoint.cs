using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Halls;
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

/// <summary><c>GET|HEAD /api/catalog/halls/{hallId}</c>: the hall with its layout; ETag = version.</summary>
public sealed class GetHallEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/halls/{hallId}",
            (
                [FromRoute] HallId hallId,
                [FromServices] GetHallHandler handler,
                HttpContext context,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(hallId, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetHall")
           .WithSummary("Reads a hall with its seating; ETag = version (304 on If-None-Match, headers only on HEAD).")
           .RequireAuthorization(CatalogPermissions.Read)
           .Produces<HallResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
