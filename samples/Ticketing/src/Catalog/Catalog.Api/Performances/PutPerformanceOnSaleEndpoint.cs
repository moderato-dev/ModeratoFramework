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
/// <c>POST /api/catalog/performances/{performanceId}/put-on-sale</c>: a draft with a complete price list goes on sale.
/// </summary>
public sealed class PutPerformanceOnSaleEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/performances/{performanceId}/put-on-sale",
            (
                [FromRoute] PerformanceId performanceId,
                [FromServices] PutPerformanceOnSaleHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(performanceId, cancellationToken).ToNoContent())
           .WithName("PutPerformanceOnSale")
           .WithSummary("Puts a draft on sale: its price list covers every zone × ticket type and it has not started.")
           .RequireAuthorization(CatalogPermissions.PerformancesManage)
           .Audited(
               "audit.performances.put-on-sale",
               (PerformanceId performanceId) => new() { ["performanceId"] = performanceId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
