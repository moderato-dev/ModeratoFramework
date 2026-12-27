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

internal sealed class EnableRoleEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/roles/{role}/enable",
            ([FromRoute] string role, [FromServices] SwitchRole handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.EnableAsync(role, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("EnableRole")
           .WithSummary("Switches a static role on again.")
           .RequirePermissionOnTenant(IdentityPermissions.RolesEnable)
           .Audited("audit.identity.role-enabled")
           .Produces<RoleResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
