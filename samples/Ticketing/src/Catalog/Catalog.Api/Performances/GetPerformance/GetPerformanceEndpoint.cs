using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Performances.GetPerformance;
using Catalog.Domain.Shared.Performances;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Catalog.Api.Performances.GetPerformance;

/// <summary><c>GET|HEAD /catalog/performances/{performanceId}</c>: the performance with its prices; ETag = version.</summary>
public sealed class GetPerformanceEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/performances/{performanceId}", HandleAsync)
           .WithName("GetPerformance")
           .WithSummary("Reads a performance with its price list; ETag = version.")
           .RequireAuthorization(CatalogPermissions.Read)
           .Produces<PerformanceResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<IResult> HandleAsync(
        PerformanceId performanceId, GetPerformanceHandler handler, IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(performanceId, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => problems.Create(error, StatusCodes.Status404NotFound));
}
