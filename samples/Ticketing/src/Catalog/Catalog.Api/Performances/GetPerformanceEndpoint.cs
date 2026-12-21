using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Performances;
using Catalog.Domain.Shared.Performances;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Catalog.Api.Performances;

/// <summary>
/// <c>GET|HEAD /api/catalog/performances/{performanceId}</c>: the performance with its prices; ETag = version.
/// </summary>
public sealed class GetPerformanceEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/performances/{performanceId}",
            (
                [FromRoute] PerformanceId performanceId,
                [FromServices] GetPerformanceHandler handler,
                HttpContext context,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(performanceId, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetPerformance")
           .WithSummary("Reads a performance with its price list; ETag = version.")
           .RequireAuthorization(CatalogPermissions.Read)
           .Produces<PerformanceResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
