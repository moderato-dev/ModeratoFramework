using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Tenants.Application;
using Moderato.Modules.Tenants.Contracts.Requests;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Contracts;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Api;

internal sealed class RenameTenantEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/{tenantId}",
            ([FromRoute] TenantId tenantId, [FromBody] RenameTenantRequest request, IfMatchVersion expected,
             [FromServices] RenameTenant handler, HttpContext context, CancellationToken cancellationToken) =>
                handler.HandleAsync(
                    new RenameTenantCommand(tenantId, request, expected.Version),
                    cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
                    error => error switch
                    {
                        InvalidTenantNameError e => Problems.Validation(e, nameof(RenameTenantRequest.Name)),
                        TenantSlugTakenError e => Problems.From(e, nameof(RenameTenantRequest.Slug)),
                        _ => Problems.From(error),
                    }))
           .WithName("RenameTenant")
           .WithSummary("Changes the name and the slug of a tenant (If-Match required).")
           .RequireAuthorization(TenantsPermissions.Rename)
           .RequireIfMatch()
           .Audited("audit.tenants.renamed")
           .Produces<TenantResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
