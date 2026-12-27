using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class MakeRoleNotDefaultEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapDelete("/roles/{role}/default",
            ([FromRoute] string role, [FromServices] SwitchRole handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.MakeNotDefaultAsync(role, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("MakeRoleNotDefault")
           .WithSummary("New users no longer get the role; nobody loses it.")
           .RequirePermissionOnTenant(IdentityPermissions.RolesSetDefault)
           .Audited("audit.identity.role-made-not-default")
           .Produces<RoleResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
