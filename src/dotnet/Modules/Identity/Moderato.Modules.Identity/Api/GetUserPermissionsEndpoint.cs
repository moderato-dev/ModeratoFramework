using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class GetUserPermissionsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/users/{userId}/permissions",
            ([FromRoute] AppUserId userId, [FromServices] ReadUserPermissions handler,
             CancellationToken cancellationToken) =>
                handler.GetAsync(userId, cancellationToken).ToResult(ok => TypedResults.Ok(ok)))
           .WithName("GetUserPermissions")
           .WithSummary("Reads the roles and permissions of a user, where each comes from, and the roles to give.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.RoleAssignmentsRead)
           .Produces<UserPermissionsResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
