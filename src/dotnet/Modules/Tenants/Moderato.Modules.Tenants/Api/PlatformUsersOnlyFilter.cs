using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Api;

// The platform is not a tenant (ADR-0062): a role inside a tenant never manages tenants, whatever permissions it holds.
internal sealed class PlatformUsersOnlyFilter : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var tenantClaim = http.RequestServices.GetRequiredService<IOptions<TenantResolutionOptions>>().Value.ClaimType;
        return http.User.HasClaim(claim => claim.Type == tenantClaim)
            ? ValueTask.FromResult<object?>(
                Problems.Create(new PlatformUserRequiredError(), StatusCodes.Status403Forbidden))
            : next(context);
    }
}

internal sealed record PlatformUserRequiredError() : RuleViolationError("tenants.platform-user-required");
