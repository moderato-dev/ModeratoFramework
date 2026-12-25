using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Contracts;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class ListUserSessionsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/users/{userId}/sessions",
            ([FromRoute] AppUserId userId, [AsParameters] PageRequest page, [FromServices] ManageUserSessions handler,
             CancellationToken cancellationToken) =>
                handler.ListAsync(userId, page, cancellationToken).ToResult(ok => TypedResults.Ok(ok)))
           .WithName("ListUserSessions")
           .WithSummary("Lists the sign-ins of a user, the last one first, and which sessions are open.")
           .RequireAuthorization(IdentityPermissions.SessionsRead)
           .Produces<PagedResult<UserSessionItem>>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
