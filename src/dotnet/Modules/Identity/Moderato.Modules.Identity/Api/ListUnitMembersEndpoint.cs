using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Contracts;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class ListUnitMembersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/units/{unitId}/members",
            ([FromRoute] Guid unitId, [AsParameters] PageRequest page, [FromServices] ReadUnitMembers handler,
             CancellationToken cancellationToken) =>
                handler.ListAsync(unitId, page, cancellationToken).ToResult(ok => TypedResults.Ok(ok)))
           .WithName("ListUnitMembers")
           .WithSummary("Lists the users with a role on a unit, or on a unit above it that also counts here.")
           .RequirePermissionOnUnit(IdentityPermissions.RoleAssignmentsRead)
           .Produces<PagedResult<UnitMemberItem>>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
