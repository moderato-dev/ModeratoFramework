using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Api;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.AccountMail;

internal static class LoginLinkEndpoints
{
    public static void MapAccount(IEndpointRouteBuilder app) =>
        app.MapDelete("/account/logins/{loginId}",
            ([FromRoute] string loginId, [FromServices] ManageLogins handler, CancellationToken cancellationToken) =>
                handler.RemoveOwnAsync(loginId, cancellationToken).ToNoContent())
           .WithName("RemoveOwnLogin")
           .WithSummary("Takes a login from the own account, never the last one; the other own sessions end.")
           .RequireAuthorization()
           .Audited(IdentityAuditKeys.LoginRemoved)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    public static void MapAdministration(IEndpointRouteBuilder app) =>
        app.MapDelete("/users/{userId}/logins/{loginId}",
            ([FromRoute] AppUserId userId, [FromRoute] string loginId, [FromServices] ManageLogins handler,
             CancellationToken cancellationToken) =>
                handler.RemoveAsync(userId, loginId, cancellationToken).ToNoContent())
           .WithName("RemoveUserLogin")
           .WithSummary("Takes a login from a user, never the last one; all sessions of the user end.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersRemoveLogin)
           .Audited(IdentityAuditKeys.LoginRemoved)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    public static void MapMerge(IEndpointRouteBuilder app) =>
        app.MapPost("/users/{userId}/merge",
            ([FromRoute] AppUserId userId, [FromBody] MergeUsersRequest request, [FromServices] ManageLogins handler,
             CancellationToken cancellationToken) =>
                handler.MergeAsync(userId, AppUserId.From(request.MergedAppUserId), cancellationToken).ToNoContent())
           .WithName("MergeUsers")
           .WithSummary("Makes one user of two: the logins and roles of the other one move to this one.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersMerge)
           .Audited(IdentityAuditKeys.UsersMerged)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
