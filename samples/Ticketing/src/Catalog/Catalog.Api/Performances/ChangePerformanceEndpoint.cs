using Catalog.Application.Contracts.Performances.Requests;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Application.Contracts;
using Catalog.Application.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;

namespace Catalog.Api.Performances;

public sealed class ChangePerformanceEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPatch("/performances/{performanceId}",
            async (
                [FromRoute] PerformanceId performanceId,
                [FromBody] JsonPatchDocument<PerformancePatch> patch,
                [FromServices] GetPerformancePatchHandler reader,
                [FromServices] ChangePerformanceHandler handler,
                HttpContext context,
                CancellationToken cancellationToken) =>
            {
                var current = await reader.HandleAsync(
                    new GetPerformancePatchQuery(performanceId),
                    cancellationToken);
                if (current.IsFailure)
                    return Problems.From(current.Error);

                var patched = patch.ApplyWithTests(current.Value.Model);
                if (patched.IsFailure)
                    return Problems.From(patched.Error);

                return await handler.HandleAsync(
                    new ChangePerformanceCommand(performanceId, patched.Value, current.Value.Version),
                    cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
                    error => error switch
                    {
                        PerformanceErrors.InvalidTitle e => Problems.Validation(e, nameof(PerformancePatch.Title)),
                        PerformanceErrors.InvalidTimes e => Problems.Validation(e, nameof(PerformancePatch.EndsAt)),
                        _ => Problems.From(error),
                    });
            })
           .WithName("ChangePerformance")
           .WithSummary(
               "Changes a performance's title or times with JSON Patch (a test of the current value before every "
               + "replace).")
           .RequireAuthorization(CatalogPermissions.PerformancesManage)
           .Audited("audit.performances.changed")
           .Produces<PerformanceResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status400BadRequest)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
