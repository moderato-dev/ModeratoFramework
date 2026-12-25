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

internal sealed class ListOwnSessionsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/account/sessions",
            async ([AsParameters] PageRequest page, [FromServices] ManageOwnSessions handler,
                   CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.ListAsync(page, cancellationToken)))
           .WithName("ListOwnSessions")
           .WithSummary("Lists the own sign-ins, the last one first, and which sessions are open.")
           .RequireAuthorization()
           .Produces<PagedResult<UserSessionItem>>()
           .ProducesValidationProblem();
}
