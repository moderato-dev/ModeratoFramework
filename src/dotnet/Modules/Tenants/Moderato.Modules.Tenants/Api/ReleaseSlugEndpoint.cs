using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Tenants.Application;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Api;

internal sealed class ReleaseSlugEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapDelete("/slugs/{slug}",
            ([FromRoute] TenantSlug slug, [FromServices] ReleaseSlug handler, CancellationToken cancellationToken) =>
                handler.HandleAsync(new ReleaseSlugCommand(slug), cancellationToken).ToNoContent())
           .WithName("ReleaseTenantSlug")
           .WithSummary("Releases a former slug: it no longer redirects and can be claimed.")
           .RequireAuthorization(Contracts.TenantsPermissions.ReleaseSlug)
           .Audited("audit.tenants.slug-released")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
