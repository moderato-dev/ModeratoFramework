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

namespace Moderato.Modules.Tenants.Api;

internal sealed class ChangeOwnTenantProfileEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/current",
            ([FromBody] ChangeTenantProfileRequest request, IfMatchVersion expected,
             [FromServices] OwnTenantProfile handler, HttpContext context, CancellationToken cancellationToken) =>
                handler.ChangeAsync(request, expected.Version, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
                    error => error switch
                    {
                        InvalidTenantNameError e => Problems.Validation(e, nameof(ChangeTenantProfileRequest.Name)),
                        InvalidTenantContactError e =>
                            Problems.Validation(e, nameof(ChangeTenantProfileRequest.ContactEmail)),
                        _ => Problems.From(error),
                    }))
           .WithName("ChangeOwnTenantProfile")
           .WithSummary("Changes the name and contact of the tenant the request works in (If-Match required).")
           .RequireAuthorization(TenantsPermissions.ProfileEdit)
           .RequireIfMatch()
           .Audited("audit.tenants.profile-changed")
           .Produces<TenantProfileResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
