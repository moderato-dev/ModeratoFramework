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

public sealed class ArchiveBranchEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/branches/{branchId}/archive",
            ([FromRoute] UnitId branchId, [FromServices] ArchiveBranchHandler handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(
                    new ArchiveBranchCommand(branchId),
                    cancellationToken).ToNoContent(error => Problems.From(error)))
           .WithName("ArchiveBranch")
           .WithSummary("Archives a branch: read-only and hidden, until it is restored.")
           .RequireAuthorization()   // the handler asks the permission on the branch
           .Audited("audit.branches.archived")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
