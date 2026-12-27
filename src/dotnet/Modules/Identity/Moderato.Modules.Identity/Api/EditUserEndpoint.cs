using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class EditUserEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/users/{userId}",
            ([FromRoute] AppUserId userId, [FromBody] EditUserRequest request, [FromServices] EditUser handler,
             CancellationToken cancellationToken) =>
                handler.EditAsync(userId, request, cancellationToken).ToNoContent())
           .WithName("EditUser")
           .WithSummary("Changes the profile of a local account.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersEdit)
           .Audited("audit.identity.user-edited")
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
