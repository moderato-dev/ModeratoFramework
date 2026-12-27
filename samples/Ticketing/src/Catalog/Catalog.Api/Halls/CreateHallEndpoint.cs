using Catalog.Application.Contracts.Halls.Requests;
using Catalog.Application.Contracts.Halls.Responses;
using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Halls;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Idempotency.AspNetCore;

namespace Catalog.Api.Halls;

public sealed class CreateHallEndpoint : IEndpoint
{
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
                        HallErrors.InvalidLayout { Problem: HallLayoutProblem.DuplicateZoneName } e =>
                            Problems.From(e, LastZoneNamed(e.Subject, request)),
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

    private static string LastZoneNamed(string name, CreateHallRequest request)
    {
        var index = request.Zones.ToList().FindLastIndex(
            zone => string.Equals(zone.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
        return $"{nameof(CreateHallRequest.Zones)}[{index}].{nameof(ZoneLayout.Name)}";
    }
}
