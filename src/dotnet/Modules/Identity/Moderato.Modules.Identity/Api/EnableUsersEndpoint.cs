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

internal sealed class EnableUsersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/users/enable",
            async ([FromBody] SwitchUsersRequest request, [FromServices] ManageUsers handler,
             [FromServices] DomainErrorLocalizer texts, CancellationToken cancellationToken) =>
                TypedResults.Ok(
                    (await handler.SwitchAsync(request.AppUserIds, isEnabled: true, cancellationToken))
                        .ToResponse(texts)))
           .WithName("EnableUsers")
           .WithSummary("Lets several disabled users in again; answers who was refused.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersEnable)
           .Audited("audit.identity.user-enabled")
           .ProducesValidationProblem();
}
