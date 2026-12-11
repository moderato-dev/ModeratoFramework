using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Performances.ChangePerformance;
using Catalog.Domain.Shared.Performances;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Results;

namespace Catalog.Api.Performances.ChangePerformance;

/// <summary>
/// <c>PATCH /catalog/performances/{performanceId}</c> (<c>application/json-patch+json</c>, <c>test</c> + <c>replace</c> only): changes the
/// title (draft or on sale) and the times (draft). The version read with the patch model guards the save.
/// </summary>
public sealed class ChangePerformanceEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPatch("/performances/{performanceId}", HandleAsync)
           .WithName("ChangePerformance")
           .WithSummary("Changes a performance's title or times with JSON Patch (a test of the current value before every replace).")
           .RequireAuthorization(CatalogPermissions.PerformancesManage)
           .Audited("audit.performances.changed")
           .Produces<PerformanceResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status400BadRequest)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        PerformanceId performanceId, JsonPatchDocument<PerformancePatch> patch, ChangePerformanceHandler handler, IProblemFactory problems,
        HttpContext context, CancellationToken cancellationToken)
    {
        var current = await handler.GetPatchModelAsync(performanceId, cancellationToken);
        if (current.IsFailure) return problems.Create(current.Error, StatusCodes.Status404NotFound);
        var patched = patch.ApplyWithTests(current.Value.Model);
        if (patched.IsFailure)
            return patched.Error switch
            {
                PatchConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
                InvalidPatchError e => problems.Create(e, StatusCodes.Status400BadRequest),
            };

        return (await handler.HandleAsync(performanceId, patched.Value, current.Value.Version, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => error switch
            {
                PerformanceNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                InvalidPerformanceTitleError e => problems.Validation(e, nameof(PerformancePatch.Title)),
                InvalidPerformanceTimesError e => problems.Validation(e, nameof(PerformancePatch.EndsAt)),
                PerformanceClosedError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                PerformanceNotDraftError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                PerformanceStartNotInFutureError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                PerformanceOverlapsError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
    }
}
