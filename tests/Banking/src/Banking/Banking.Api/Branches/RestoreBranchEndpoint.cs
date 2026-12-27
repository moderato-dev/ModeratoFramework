using Banking.Application.Branches;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Units.Primitives;

namespace Banking.Api.Branches;

public sealed class RestoreBranchEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/branches/{branchId}/restore",
            ([FromRoute] UnitId branchId, [FromServices] RestoreBranchHandler handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(
                    new RestoreBranchCommand(branchId),
                    cancellationToken).ToNoContent(error => Problems.From(error)))
           .WithName("RestoreBranch")
           .WithSummary("Brings an archived branch back.")
           .RequireAuthorization()   // the handler asks the permission on the branch
           .Audited("audit.branches.restored")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
