using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class MakeRoleDefaultEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/roles/{role}/default",
            ([FromRoute] string role, [FromBody] MakeRoleDefaultRequest request,
             [FromServices] SwitchRole handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.MakeDefaultAsync(role, request.ConfirmedUsers, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("MakeRoleDefault")
           .WithSummary("Gives a role to every user, existing and new, after confirmation of their number.")
           .RequirePermissionOnTenant(IdentityPermissions.RolesSetDefault)
           .Audited("audit.identity.role-made-default")
           .Produces<RoleResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
