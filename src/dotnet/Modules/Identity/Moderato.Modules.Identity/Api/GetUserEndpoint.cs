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

internal sealed class GetUserEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/users/{userId}",
            ([FromRoute] AppUserId userId, [FromServices] ReadUser handler, CancellationToken cancellationToken) =>
                handler.GetAsync(userId, cancellationToken).ToResult(ok => TypedResults.Ok(ok)))
           .WithName("GetUser")
           .WithSummary("Reads a user: the profile and the ways to sign in.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersRead)
           .Produces<UserResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
