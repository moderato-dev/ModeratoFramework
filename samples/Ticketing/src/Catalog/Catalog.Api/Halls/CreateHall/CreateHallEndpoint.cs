using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Halls.CreateHall;
using Catalog.Domain.Shared.Halls;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;

namespace Catalog.Api.Halls.CreateHall;

/// <summary><c>POST /catalog/halls</c>: creates a hall with its layout.</summary>
public sealed class CreateHallEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/halls", HandleAsync)
           .WithName("CreateHall")
           .WithSummary("Creates a hall with its seating (at most 500 seats, seat labels unique within the hall).")
           .RequireAuthorization(CatalogPermissions.HallsManage)
           .RequireIdempotencyKey()
           .Audited("audit.halls.created", (CreateHallRequest request) => new() { ["hallName"] = request.Name })
           .Produces<CreateHallResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        CreateHallRequest request, CreateHallHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).Match(
            ok => TypedResults.Created($"/catalog/halls/{ok.HallId}", ok),
            error => error switch
            {
                InvalidHallNameError e => problems.Validation(e, nameof(CreateHallRequest.Name)),
                InvalidHallLayoutError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                HallCapacityExceededError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
            });
}
