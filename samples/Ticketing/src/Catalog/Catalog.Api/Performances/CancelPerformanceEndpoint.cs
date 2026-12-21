using Catalog.Application.Contracts;
using Catalog.Application.Performances;
using Catalog.Domain.Shared.Performances;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;

namespace Catalog.Api.Performances;

/// <summary>
/// <c>POST /api/catalog/performances/{performanceId}/cancel</c>: cancels a draft or a performance on sale until it
/// starts.
/// </summary>
public sealed class CancelPerformanceEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/performances/{performanceId}/cancel",
            (
                [FromRoute] PerformanceId performanceId,
                [FromServices] CancelPerformanceHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(performanceId, cancellationToken).ToNoContent())
           .WithName("CancelPerformance")
           .WithSummary("Cancels a draft or a performance on sale, until it starts.")
           .RequireAuthorization(CatalogPermissions.PerformancesManage)
           .Audited(
               "audit.performances.cancelled",
               (PerformanceId performanceId) => new() { ["performanceId"] = performanceId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
