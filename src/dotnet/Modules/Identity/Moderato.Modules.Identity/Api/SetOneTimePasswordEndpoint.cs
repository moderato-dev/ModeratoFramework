using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class SetOneTimePasswordEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/users/{userId}/one-time-password",
            ([FromRoute] AppUserId userId, [FromServices] EditUser handler, HttpContext context,
             CancellationToken cancellationToken) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return handler.SetOneTimePasswordAsync(userId, cancellationToken).ToResult(ok => TypedResults.Ok(ok));
            })
           .WithName("SetOneTimePassword")
           .WithSummary("Gives a local account a one-time password, shown once; every session of the user ends.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersSetOneTimePassword)
           .Audited("audit.identity.one-time-password-set")
           .Produces<OneTimePasswordResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
