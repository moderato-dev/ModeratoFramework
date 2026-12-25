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

internal sealed class EndUserSessionEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapDelete("/users/{userId}/sessions/{sessionId}",
            ([FromRoute] AppUserId userId, [FromRoute] Guid sessionId, [FromServices] ManageUserSessions handler,
             CancellationToken cancellationToken) =>
                handler.EndAsync(userId, sessionId, cancellationToken).ToNoContent())
           .WithName("EndUserSession")
           .WithSummary("Ends one session of a user.")
           .RequireAuthorization(IdentityPermissions.SessionsEnd)
           .Audited("audit.identity.user-session-ended")
           .ProducesProblem(StatusCodes.Status404NotFound);
}
