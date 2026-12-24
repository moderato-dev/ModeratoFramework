using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Tenants.Contracts;

namespace Moderato.Modules.Tenants.Api;

internal sealed class CreateTenantEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/",
            ([FromBody] CreateTenantRequest request, [FromServices] ITenants tenants,
             CancellationToken cancellationToken) =>
                tenants.CreateAsync(new NewTenant(request.Slug, request.Name), cancellationToken).ToCreated(
                    "GetTenant",
                    ok => new { tenantId = ok.TenantId },
                    error => error switch
                    {
                        InvalidTenantNameError e => Problems.Validation(e, nameof(CreateTenantRequest.Name)),
                        _ => Problems.From(error),
                    }))
           .WithName("CreateTenant")
           .WithSummary("Creates a tenant.")
           .RequireAuthorization(TenantsPermissions.Create)
           .Audited("audit.tenants.created")
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);
}
