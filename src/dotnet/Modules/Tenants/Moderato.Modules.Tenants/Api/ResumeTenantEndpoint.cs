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

internal sealed class ResumeTenantEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/{tenantId}/resume",
            ([FromRoute] TenantId tenantId, [FromServices] ChangeTenantStatus handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.ResumeAsync(tenantId, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("ResumeTenant")
           .WithSummary("Lifts the suspension of a tenant.")
           .RequireAuthorization(TenantsPermissions.Resume)
           .Audited("audit.tenants.resumed")
           .Produces<TenantResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
