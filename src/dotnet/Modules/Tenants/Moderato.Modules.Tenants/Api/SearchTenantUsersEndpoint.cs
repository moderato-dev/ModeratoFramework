using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Queries;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Tenants.Application;
using Moderato.Modules.Tenants.Contracts;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Api;

internal sealed class SearchTenantUsersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/{tenantId}/users",
            ([FromRoute] TenantId tenantId, [FromBody] UsersQuery query, [FromServices] ManageTenantUsers handler,
             CancellationToken cancellationToken) =>
                handler.SearchAsync(tenantId, query, cancellationToken).ToOk())
           .WithName("SearchTenantUsers")
           .WithSummary("Lists the users of a tenant.")
           .RequireAuthorization(TenantsPermissions.UsersRead)
           .Produces<PagedResult<UserListItem>>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
