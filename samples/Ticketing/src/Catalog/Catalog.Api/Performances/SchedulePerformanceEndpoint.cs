using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;

namespace Catalog.Api.Performances;

/// <summary>
/// <c>POST /api/catalog/performances</c> with <c>Idempotency-Key</c>: schedules a draft performance in a hall.
/// </summary>
public sealed class SchedulePerformanceEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/performances",
            (
                [FromBody] SchedulePerformanceRequest request,
                [FromServices] SchedulePerformanceHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToCreated(
                    "GetPerformance",
                    ok => new { performanceId = ok.PerformanceId },
                    error => error switch
                    {
                        PerformanceErrors.InvalidTitle e => Problems.Validation(
                            e,
                            nameof(SchedulePerformanceRequest.Title)),
                        PerformanceErrors.InvalidTimes e => Problems.Validation(
                            e,
                            nameof(SchedulePerformanceRequest.EndsAt)),
                        _ => Problems.From(error),
                    }))
           .WithName("SchedulePerformance")
           .WithSummary(
               "Schedules a draft performance in a hall: in the future, 60 minutes from the hall's other performances.")
           .RequireAuthorization(CatalogPermissions.PerformancesManage)
           .RequireIdempotencyKey()
           .Audited(
               "audit.performances.scheduled",
               (SchedulePerformanceRequest request) => new() { ["title"] = request.Title })
           .Produces<SchedulePerformanceResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
