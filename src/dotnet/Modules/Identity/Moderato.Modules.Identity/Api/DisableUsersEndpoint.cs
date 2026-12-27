using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing.AspNetCore;
using Moderato.Localization;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class DisableUsersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/users/disable",
            async ([FromBody] SwitchUsersRequest request, [FromServices] ManageUsers handler,
             [FromServices] DomainErrorLocalizer texts, CancellationToken cancellationToken) =>
                TypedResults.Ok(
                    (await handler.SwitchAsync(request.AppUserIds, isEnabled: false, cancellationToken))
                        .ToResponse(texts)))
           .WithName("DisableUsers")
           .WithSummary("Disables several users: no sign-in, and their sessions end; answers who was refused.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersDisable)
           .Audited("audit.identity.user-disabled")
           .ProducesValidationProblem();
}
