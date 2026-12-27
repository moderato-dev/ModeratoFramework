using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class PreviewDefaultRoleEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/roles/{role}/default",
            ([FromRoute] string role, [FromServices] ReadRoles handler, CancellationToken cancellationToken) =>
                handler.PreviewDefaultAsync(role, cancellationToken).ToResult(ok => TypedResults.Ok(ok)))
           .WithName("PreviewDefaultRole")
           .WithSummary("Counts the existing users that get the role when it becomes a default role.")
           .RequirePermissionOnTenant(IdentityPermissions.RolesSetDefault)
           .Produces<DefaultRolePreviewResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
