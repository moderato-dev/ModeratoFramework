using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class RemoveRoleEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapDelete("/users/{userId}/roles/{role}",
            ([FromRoute] AppUserId userId, [FromRoute] string role, [FromQuery] Guid? unitId,
             [FromServices] AssignRole handler, CancellationToken cancellationToken) =>
                handler.RemoveAsync(userId, role, unitId, cancellationToken).ToNoContent())
           .WithName("RemoveRole")
           .WithSummary("Takes a role from a user.")
           .RequirePermissionOnUnit(IdentityPermissions.RoleAssignmentsRemove)
           .Audited("audit.identity.role-removed")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
