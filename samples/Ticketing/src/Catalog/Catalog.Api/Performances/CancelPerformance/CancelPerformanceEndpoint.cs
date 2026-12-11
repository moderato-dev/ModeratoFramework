using Catalog.Application.Contracts;
using Catalog.Application.Performances.CancelPerformance;
using Catalog.Domain.Shared.Performances;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Results;

namespace Catalog.Api.Performances.CancelPerformance;

/// <summary><c>POST /catalog/performances/{performanceId}/cancel</c>: cancels a draft or a performance on sale until it starts.</summary>
public sealed class CancelPerformanceEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/performances/{performanceId}/cancel", HandleAsync)
           .WithName("CancelPerformance")
           .WithSummary("Cancels a draft or a performance on sale, until it starts.")
           .RequireAuthorization(CatalogPermissions.PerformancesManage)
           .Audited("audit.performances.cancelled", (PerformanceId performanceId) => new() { ["performanceId"] = performanceId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        PerformanceId performanceId, CancelPerformanceHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(performanceId, cancellationToken)).Match(
            () => TypedResults.NoContent(),
            error => error switch
            {
                PerformanceNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                PerformanceClosedError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                PerformanceStartNotInFutureError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
}
