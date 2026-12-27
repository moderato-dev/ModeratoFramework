using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Tenants.Application;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Contracts;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Api;

internal sealed class GetTenantEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/{tenantId}",
            ([FromRoute] TenantId tenantId, [FromServices] GetTenant handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(new GetTenantQuery(tenantId), cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetTenant")
           .WithSummary("Reads a tenant and its former slugs.")
           .RequireAuthorization(TenantsPermissions.Read)
           .Produces<TenantResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
