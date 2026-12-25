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

internal sealed class DisableUserEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/users/{userId}/disable",
            ([FromRoute] AppUserId userId, [FromServices] ManageUsers handler, CancellationToken cancellationToken) =>
                handler.DisableAsync(userId, cancellationToken).ToNoContent())
           .WithName("DisableUser")
           .WithSummary("Disables a user: no sign-in, and every session and connected application ends.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersDisable)
           .Audited("audit.identity.user-disabled")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
