using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.Modules.Identity.Application;

namespace Moderato.Modules.Identity.Api;

internal sealed class GetUserAccessEndpoint : IEndpoint
{
    // For the navigation: every signed-in user may ask, and nothing to see is an answer.
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/users/access",
            async ([FromServices] ReadUsers handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.GetAccessAsync(cancellationToken)))
           .WithName("GetUserAccess")
           .WithSummary("What the caller may do with users, on any level.")
           .RequireAuthorization();
}
