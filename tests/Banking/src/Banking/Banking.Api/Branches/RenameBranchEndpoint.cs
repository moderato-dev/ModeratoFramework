using Banking.Application.Branches;
using Banking.Application.Contracts.Branches.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.Api.Branches;

public sealed class RenameBranchEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/branches/{branchId}",
            ([FromRoute] UnitId branchId, [FromBody] RenameBranchRequest request,
             [FromServices] RenameBranchHandler handler, CancellationToken cancellationToken) =>
                handler.HandleAsync(new RenameBranchCommand(branchId, request), cancellationToken).ToNoContent(
                    error => error switch
                    {
                        InvalidUnitNameError e => Problems.Validation(e, nameof(RenameBranchRequest.Name)),
                        UnitSlugTakenError e => Problems.From(e, nameof(RenameBranchRequest.Slug)),
                        _ => Problems.From(error),
                    }))
           .WithName("RenameBranch")
           .WithSummary("Changes the name and the slug of a branch.")
           .RequireAuthorization()   // the handler asks the permission on the branch
           .Audited("audit.branches.renamed")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
