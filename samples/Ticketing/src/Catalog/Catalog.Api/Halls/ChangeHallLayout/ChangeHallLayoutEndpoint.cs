using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Halls.ChangeHallLayout;
using Catalog.Domain.Shared.Halls;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Results;

namespace Catalog.Api.Halls.ChangeHallLayout;

/// <summary><c>PUT /catalog/halls/{hallId}/layout</c> with <c>If-Match</c>: replaces the hall's seating.</summary>
public sealed class ChangeHallLayoutEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/halls/{hallId}/layout", HandleAsync)
           .WithName("ChangeHallLayout")
           .WithSummary("Replaces a hall's seating; not while performances are still to come in the hall.")
           .RequireAuthorization(CatalogPermissions.HallsManage)
           .RequireIfMatch()
           .Audited("audit.halls.layout-changed", (ChangeHallLayoutRequest request) => new() { ["zones"] = request.Zones.Count })
           .Produces<HallResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        HallId hallId, ChangeHallLayoutRequest request, IfMatchVersion expected, ChangeHallLayoutHandler handler, IProblemFactory problems,
        HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(hallId, request, expected.Version, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => error switch
            {
                HallNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                StaleVersionError e => problems.Create(e, StatusCodes.Status412PreconditionFailed),
                InvalidHallLayoutError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                HallCapacityExceededError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                HallHasFuturePerformancesError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
}
