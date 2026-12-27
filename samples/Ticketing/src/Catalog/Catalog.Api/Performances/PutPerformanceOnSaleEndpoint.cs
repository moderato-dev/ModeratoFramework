using Catalog.Application.Contracts;
using Catalog.Application.Performances;
using Catalog.Domain.Shared.Performances;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;

namespace Catalog.Api.Performances;

public sealed class PutPerformanceOnSaleEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/performances/{performanceId}/put-on-sale",
            (
                [FromRoute] PerformanceId performanceId,
                [FromServices] PutPerformanceOnSaleHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(new PutPerformanceOnSaleCommand(performanceId), cancellationToken).ToNoContent())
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
