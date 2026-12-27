using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class EditRoleEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/roles/{role}",
            ([FromRoute] string role, [FromBody] SaveRoleRequest request, IfMatchVersion expected,
             [FromServices] ChangeOwnRole handler, HttpContext context, CancellationToken cancellationToken) =>
                handler.EditAsync(role, request, expected.Version, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
                    error => error switch
                    {
                        InvalidRoleNameError e => Problems.Validation(e, nameof(SaveRoleRequest.Name)),
                        UnknownPermissionsError e => Problems.Validation(e, nameof(SaveRoleRequest.Permissions)),
                        RoleNameTakenError e => Problems.From(e, nameof(SaveRoleRequest.Name)),
                        _ => Problems.From(error),
                    }))
           .WithName("EditRole")
           .WithSummary("Changes the name, description and permissions of an own role (If-Match required).")
           .RequirePermissionOnTenant(IdentityPermissions.RolesEdit)
           .RequireIfMatch()
           .Audited("audit.identity.role-edited")
           .Produces<RoleResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
