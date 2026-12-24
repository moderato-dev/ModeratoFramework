using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class AssignRoleEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/users/{userId}/roles/{role}",
            ([FromRoute] AppUserId userId, [FromRoute] string role, [FromQuery] Guid? unitId,
             [FromServices] AssignRole handler, CancellationToken cancellationToken) =>
                handler.AssignAsync(userId, role, unitId, cancellationToken).ToNoContent())
           .WithName("AssignRole")
           .WithSummary("Gives a role to a user: on a unit, or for the whole tenant (the whole app outside a tenant).")
           .RequirePermissionOnUnit(IdentityPermissions.RoleAssignmentsAssign)
           .Audited("audit.identity.role-assigned")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
