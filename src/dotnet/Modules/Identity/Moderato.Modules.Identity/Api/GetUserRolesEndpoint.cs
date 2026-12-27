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

internal sealed class GetUserRolesEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/users/{userId}/roles",
            ([FromRoute] AppUserId userId, [FromServices] AssignRole handler, CancellationToken cancellationToken) =>
                handler.GetAsync(userId, cancellationToken).ToResult(ok => TypedResults.Ok(ok)))
           .WithName("GetUserRoles")
           .WithSummary("Reads the roles of a user, on every level.")
           .RequireAuthorization(IdentityPermissions.RoleAssignmentsRead)
           .Produces<UserRolesResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
