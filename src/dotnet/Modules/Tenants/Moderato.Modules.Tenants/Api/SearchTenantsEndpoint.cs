using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Tenants.Application;
using Moderato.Modules.Tenants.Contracts.Queries;
using Moderato.Modules.Tenants.Contracts;

namespace Moderato.Modules.Tenants.Api;

internal sealed class SearchTenantsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/",
            async ([FromBody] TenantsQuery query, [FromServices] ITenantStore tenants,
                   CancellationToken cancellationToken) =>
                TypedResults.Ok(await tenants.SearchAsync(query, cancellationToken)))
           .WithName("SearchTenants")
           .WithSummary("Lists the tenants.")
           .RequireAuthorization(TenantsPermissions.Read);
}
