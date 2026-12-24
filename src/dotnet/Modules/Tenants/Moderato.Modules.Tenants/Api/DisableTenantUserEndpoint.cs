using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Tenants.Application;
using Moderato.Modules.Tenants.Contracts;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Api;

internal sealed class DisableTenantUserEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/{tenantId}/users/{userId}/disable",
            ([FromRoute] TenantId tenantId, [FromRoute] Guid userId, [FromServices] ManageTenantUsers handler,
             CancellationToken cancellationToken) =>
                handler.DisableAsync(tenantId, userId, cancellationToken).ToNoContent())
           .WithName("DisableTenantUser")
           .WithSummary("Disables a user of a tenant: no sign-in, and the session ends.")
           .RequireAuthorization(TenantsPermissions.UsersDisable)
           .Audited("audit.tenants.user-disabled")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
