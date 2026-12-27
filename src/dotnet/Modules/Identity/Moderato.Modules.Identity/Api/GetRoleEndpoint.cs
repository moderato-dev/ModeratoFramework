using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class GetRoleEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/roles/{role}",
            ([FromRoute] string role, [FromServices] ReadRoles handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.GetAsync(role, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetRole")
           .WithSummary("Reads a role.")
           .RequireAuthorization(IdentityPermissions.RolesRead)
           .Produces<RoleResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
