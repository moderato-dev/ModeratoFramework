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

namespace Moderato.Modules.Tenants.Api;

internal sealed class GetOwnTenantProfileEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/current",
            ([FromServices] OwnTenantProfile handler, HttpContext context, CancellationToken cancellationToken) =>
                handler.GetAsync(cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetOwnTenantProfile")
           .WithSummary("Reads the name and contact of the tenant the request works in.")
           .RequireAuthorization(TenantsPermissions.ProfileRead)
           .Produces<TenantProfileResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
