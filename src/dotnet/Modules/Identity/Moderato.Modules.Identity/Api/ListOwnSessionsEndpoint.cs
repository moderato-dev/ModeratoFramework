using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;

namespace Moderato.Modules.Identity.Api;

internal sealed class ListOwnSessionsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/account/sessions",
            async ([FromQuery] bool? isOpen, [AsParameters] PageRequest page, [FromServices] ManageOwnSessions handler,
                   CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.ListAsync(isOpen, page, cancellationToken)))
           .WithName("ListOwnSessions")
           .WithSummary("Lists the own sign-ins, the last one first; isOpen=true: only where the user is still "
               + "signed in.")
           .RequireAuthorization()
           .Produces<PagedResult<UserSessionItem>>()
           .ProducesValidationProblem();
}
