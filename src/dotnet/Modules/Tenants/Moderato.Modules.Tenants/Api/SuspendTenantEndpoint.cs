using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Tenants.Application;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Contracts;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Api;

internal sealed class SuspendTenantEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/{tenantId}/suspend",
            ([FromRoute] TenantId tenantId, [FromServices] ChangeTenantStatus handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.SuspendAsync(tenantId, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("SuspendTenant")
           .WithSummary("Suspends a tenant: nobody gets in, the data is kept.")
           .RequireAuthorization(TenantsPermissions.Suspend)
           .Audited("audit.tenants.suspended")
           .Produces<TenantResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
