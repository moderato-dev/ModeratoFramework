using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Performances.SetPriceList;
using Catalog.Domain.Shared.Performances;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Results;

namespace Catalog.Api.Performances.SetPriceList;

/// <summary><c>PUT /catalog/performances/{performanceId}/price-list</c> with <c>If-Match</c>: replaces a draft's price list.</summary>
public sealed class SetPriceListEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/performances/{performanceId}/price-list", HandleAsync)
           .WithName("SetPriceList")
           .WithSummary("Replaces a draft's price list (euro cents per zone × ticket type); immutable once on sale.")
           .RequireAuthorization(CatalogPermissions.PerformancesManage)
           .RequireIfMatch()
           .Audited("audit.performances.price-list-set", (SetPriceListRequest request) => new() { ["prices"] = request.Prices.Count })
           .Produces<PerformanceResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        PerformanceId performanceId, SetPriceListRequest request, IfMatchVersion expected, SetPriceListHandler handler, IProblemFactory problems,
        HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(performanceId, request, expected.Version, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => error switch
            {
                PerformanceNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                StaleVersionError e => problems.Create(e, StatusCodes.Status412PreconditionFailed),
                DuplicatePriceError e => problems.Validation(e, nameof(SetPriceListRequest.Prices)),
                PerformanceNotDraftError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                UnknownZoneError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
}
