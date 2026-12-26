using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class EnableUserEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/users/{userId}/enable",
            ([FromRoute] AppUserId userId, [FromServices] ManageUsers handler, CancellationToken cancellationToken) =>
                handler.EnableAsync(userId, cancellationToken).ToNoContent())
           .WithName("EnableUser")
           .WithSummary("Lets a disabled user in again.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersEnable)
           .Audited("audit.identity.user-enabled")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
