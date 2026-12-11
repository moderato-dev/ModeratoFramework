using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Performances.SchedulePerformance;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;

namespace Catalog.Api.Performances.SchedulePerformance;

/// <summary><c>POST /catalog/performances</c> with <c>Idempotency-Key</c>: schedules a draft performance in a hall.</summary>
public sealed class SchedulePerformanceEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/performances", HandleAsync)
           .WithName("SchedulePerformance")
           .WithSummary("Schedules a draft performance in a hall: in the future, 60 minutes from the hall's other performances.")
           .RequireAuthorization(CatalogPermissions.PerformancesManage)
           .RequireIdempotencyKey()
           .Audited("audit.performances.scheduled", (SchedulePerformanceRequest request) => new() { ["title"] = request.Title })
           .Produces<SchedulePerformanceResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        SchedulePerformanceRequest request, SchedulePerformanceHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).Match(
            ok => TypedResults.Created($"/catalog/performances/{ok.PerformanceId}", ok),
            error => error switch
            {
                InvalidPerformanceTitleError e => problems.Validation(e, nameof(SchedulePerformanceRequest.Title)),
                InvalidPerformanceTimesError e => problems.Validation(e, nameof(SchedulePerformanceRequest.EndsAt)),
                HallNotFoundError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),   // a reference in the body, not the resource
                PerformanceStartNotInFutureError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                PerformanceOverlapsError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
            });
}
