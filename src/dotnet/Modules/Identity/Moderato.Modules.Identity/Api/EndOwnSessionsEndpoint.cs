using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Identity.Application;

namespace Moderato.Modules.Identity.Api;

internal sealed class EndOwnSessionsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapDelete("/account/sessions",
            async ([FromServices] ManageOwnSessions handler, CancellationToken cancellationToken) =>
            {
                await handler.EndAsync(sessionId: null, cancellationToken);
                return TypedResults.NoContent();
            })
           .WithName("EndOwnSessions")
           .WithSummary("Signs the user out everywhere, this session included.")
           .RequireAuthorization()
           .Audited("audit.identity.own-sessions-ended");
}
