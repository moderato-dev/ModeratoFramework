using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class EndUserSessionsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapDelete("/users/{userId}/sessions",
            ([FromRoute] AppUserId userId, [FromServices] ManageUserSessions handler,
             CancellationToken cancellationToken) =>
                handler.EndAsync(userId, sessionId: null, cancellationToken).ToNoContent())
           .WithName("EndUserSessions")
           .WithSummary("Signs a user out everywhere.")
           .RequireAuthorization(IdentityPermissions.SessionsEnd)
           .Audited("audit.identity.user-sessions-ended")
           .ProducesProblem(StatusCodes.Status404NotFound);
}
