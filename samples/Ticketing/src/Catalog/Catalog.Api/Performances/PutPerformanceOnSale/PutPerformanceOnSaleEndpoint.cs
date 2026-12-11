using Catalog.Application.Contracts;
using Catalog.Application.Performances.PutPerformanceOnSale;
using Catalog.Domain.Shared.Performances;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Results;

namespace Catalog.Api.Performances.PutPerformanceOnSale;

/// <summary><c>POST /catalog/performances/{performanceId}/put-on-sale</c>: a draft with a complete price list goes on sale.</summary>
public sealed class PutPerformanceOnSaleEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/performances/{performanceId}/put-on-sale", HandleAsync)
           .WithName("PutPerformanceOnSale")
           .WithSummary("Puts a draft on sale: its price list covers every zone × ticket type and it has not started.")
           .RequireAuthorization(CatalogPermissions.PerformancesManage)
           .Audited("audit.performances.put-on-sale", (PerformanceId performanceId) => new() { ["performanceId"] = performanceId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        PerformanceId performanceId, PutPerformanceOnSaleHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(performanceId, cancellationToken)).Match(
            () => TypedResults.NoContent(),
            error => error switch
            {
                PerformanceNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                PerformanceNotDraftError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                PerformanceStartNotInFutureError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                PriceListIncompleteError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
}
