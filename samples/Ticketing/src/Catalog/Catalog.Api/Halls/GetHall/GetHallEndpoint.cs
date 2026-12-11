using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Halls.GetHall;
using Catalog.Domain.Shared.Halls;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Catalog.Api.Halls.GetHall;

/// <summary><c>GET|HEAD /catalog/halls/{hallId}</c>: the hall with its layout; ETag = version.</summary>
public sealed class GetHallEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/halls/{hallId}", HandleAsync)
           .WithName("GetHall")
           .WithSummary("Reads a hall with its seating; ETag = version (304 on If-None-Match, headers only on HEAD).")
           .RequireAuthorization(CatalogPermissions.Read)
           .Produces<HallResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<IResult> HandleAsync(
        HallId hallId, GetHallHandler handler, IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(hallId, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => problems.Create(error, StatusCodes.Status404NotFound));
}
