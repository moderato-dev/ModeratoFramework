using Banking.Application.Branches;
using Banking.Application.Contracts.Branches.Requests;
using Banking.Application.Contracts.Branches.Responses;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Idempotency.AspNetCore;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.Api.Branches;

public sealed class CreateBranchEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/regions/{regionId}/branches",
            ([FromRoute] UnitId regionId, [FromBody] CreateBranchRequest request,
             [FromServices] CreateBranchHandler handler, CancellationToken cancellationToken) =>
                handler.HandleAsync(new CreateBranchCommand(regionId, request), cancellationToken).ToResult(
                    ok => TypedResults.Created((string?)null, ok),
                    error => error switch
                    {
                        InvalidUnitNameError e => Problems.Validation(e, nameof(CreateBranchRequest.Name)),
                        UnitSlugTakenError e => Problems.From(e, nameof(CreateBranchRequest.Slug)),
                        _ => Problems.From(error),
                    }))
           .WithName("CreateBranch")
           .WithSummary("Opens a branch in a region.")
           .RequireAuthorization()   // the handler asks the permission on the region
           .RequireIdempotencyKey()
           .Audited("audit.branches.created")
           .Produces<CreateBranchResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
