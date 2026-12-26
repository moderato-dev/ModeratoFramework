using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class DeleteRoleEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapDelete("/roles/{role}",
            ([FromRoute] string role, [FromServices] ChangeOwnRole handler, CancellationToken cancellationToken) =>
                handler.DeleteAsync(role, cancellationToken).ToNoContent())
           .WithName("DeleteRole")
           .WithSummary("Deletes an own role; its users lose it.")
           .RequirePermissionOnTenant(IdentityPermissions.RolesDelete)
           .Audited("audit.identity.role-deleted")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
