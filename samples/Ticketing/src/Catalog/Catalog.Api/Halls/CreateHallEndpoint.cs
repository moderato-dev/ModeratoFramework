using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;

namespace Catalog.Api.Halls;

/// <summary><c>POST /api/catalog/halls</c>: creates a hall with its layout.</summary>
public sealed class CreateHallEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/halls",
            (
                [FromBody] CreateHallRequest request,
                [FromServices] CreateHallHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToCreated(
                    "GetHall",
                    ok => new { hallId = ok.HallId },
                    error => error switch
                    {
                        HallErrors.InvalidName e => Problems.Validation(e, nameof(CreateHallRequest.Name)),
                        _ => Problems.From(error),
                    }))
           .WithName("CreateHall")
           .WithSummary("Creates a hall with its seating (at most 500 seats, seat labels unique within the hall).")
           .RequireAuthorization(CatalogPermissions.HallsManage)
           .RequireIdempotencyKey()
           .Audited("audit.halls.created", (CreateHallRequest request) => new() { ["hallName"] = request.Name })
           .Produces<CreateHallResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
