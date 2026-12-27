using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Application;
using Moderato.Modules.Tenants.Contracts.Requests;
using Moderato.Modules.Tenants.Contracts;

namespace Moderato.Modules.Tenants.Api;

internal sealed class CreateTenantEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/",
            ([FromBody] CreateTenantRequest request, [FromServices] CreateTenantWithAdmin handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToCreated(
                    "GetTenant",
                    ok => new { tenantId = ok.TenantId },
                    error => error switch
                    {
                        InvalidTenantNameError e => Problems.Validation(e, nameof(CreateTenantRequest.Name)),
                        InvalidAdminEmailError e =>
                            Problems.Validation(e, nameof(CreateTenantRequest.FirstAdminEmail)),
                        TenantSlugTakenError e => Problems.From(e, nameof(CreateTenantRequest.Slug)),
                        _ => Problems.From(error),
                    }))
           .WithName("CreateTenant")
           .WithSummary("Creates a tenant.")
           .RequireAuthorization(TenantsPermissions.Create)
           .Audited("audit.tenants.created")
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
