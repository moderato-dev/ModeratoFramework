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
            async ([FromServices] ManageOwnSessions handler, CancellationToken cancellationToken,
                   [FromQuery(Name = "keepCurrent")] bool isCurrentKept = false) =>
            {
                await handler.EndAllAsync(isCurrentKept, cancellationToken);
                return TypedResults.NoContent();
            })
           .WithName("EndOwnSessions")
           .WithSummary("Signs the user out everywhere; keepCurrent=true: everywhere else.")
           .RequireAuthorization()
           .Audited(IdentityAuditKeys.OwnSessionsEnded);
}
