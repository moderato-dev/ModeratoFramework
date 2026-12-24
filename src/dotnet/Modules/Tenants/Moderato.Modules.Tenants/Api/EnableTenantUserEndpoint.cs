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

internal sealed class EnableTenantUserEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/{tenantId}/users/{userId}/enable",
            ([FromRoute] TenantId tenantId, [FromRoute] Guid userId, [FromServices] ManageTenantUsers handler,
             CancellationToken cancellationToken) =>
                handler.EnableAsync(tenantId, userId, cancellationToken).ToNoContent())
           .WithName("EnableTenantUser")
           .WithSummary("Lets a disabled user of a tenant in again.")
           .RequireAuthorization(TenantsPermissions.UsersEnable)
           .Audited("audit.tenants.user-enabled")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
