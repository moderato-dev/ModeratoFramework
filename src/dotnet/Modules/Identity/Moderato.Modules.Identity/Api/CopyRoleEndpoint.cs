using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class CopyRoleEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/roles/{role}/copy",
            ([FromRoute] string role, [FromBody] CopyRoleRequest request, [FromServices] ChangeOwnRole handler,
             CancellationToken cancellationToken) =>
                handler.CopyAsync(role, request, cancellationToken).ToCreated(
                    "GetRole",
                    ok => new { role = ok.Role },
                    error => error switch
                    {
                        InvalidRoleNameError e => Problems.Validation(e, nameof(SaveRoleRequest.Name)),
                        UnknownPermissionsError e => Problems.Validation(e, nameof(SaveRoleRequest.Permissions)),
                        RoleNameTakenError e => Problems.From(e, nameof(SaveRoleRequest.Name)),
                        _ => Problems.From(error),
                    }))
           .WithName("CopyRole")
           .WithSummary("Copies a role, static or own, to a new own role.")
           .RequirePermissionOnTenant(IdentityPermissions.RolesCopy)
           .Audited("audit.identity.role-copied")
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
