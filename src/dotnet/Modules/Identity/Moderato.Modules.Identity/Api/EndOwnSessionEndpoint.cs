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

internal sealed class EndOwnSessionEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapDelete("/account/sessions/{sessionId}",
            async ([FromRoute] Guid sessionId, [FromServices] ManageOwnSessions handler,
             CancellationToken cancellationToken) =>
            {
                await handler.EndAsync(sessionId, cancellationToken);
                return TypedResults.NoContent();
            })
           .WithName("EndOwnSession")
           .WithSummary("Ends one own session.")
           .RequireAuthorization()
           .Audited("audit.identity.own-session-ended");
}
