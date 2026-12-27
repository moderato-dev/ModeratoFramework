using Catalog.Application.Contracts.Performances.Requests;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Application.Contracts;
using Catalog.Application.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;

namespace Catalog.Api.Performances;

public sealed class SetPriceListEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/performances/{performanceId}/price-list",
            ([FromRoute] PerformanceId performanceId, [FromBody] SetPriceListRequest request, IfMatchVersion expected,
             [FromServices] SetPriceListHandler handler, HttpContext context, CancellationToken cancellationToken) =>
                handler.HandleAsync(
                    new SetPriceListCommand(performanceId, request, expected.Version),
                    cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
                    error => error switch
                    {
                        PerformanceErrors.InvalidPrice e => Problems.Validation(
                            e,
                            nameof(SetPriceListRequest.Prices)),
                        PerformanceErrors.DuplicatePrice e => Problems.Validation(
                            e,
                            nameof(SetPriceListRequest.Prices)),
                        _ => Problems.From(error),
                    }))
           .WithName("SetPriceList")
           .WithSummary("Replaces a draft's price list (euro cents per zone × ticket type); immutable once on sale.")
           .RequireAuthorization(CatalogPermissions.PerformancesManage)
           .RequireIfMatch()
           .Audited(
               "audit.performances.price-list-set",
               (SetPriceListRequest request) => new() { ["prices"] = request.Prices.Count })
           .Produces<PerformanceResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
