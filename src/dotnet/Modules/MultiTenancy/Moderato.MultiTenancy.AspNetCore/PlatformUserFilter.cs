using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Moderato.MultiTenancy.AspNetCore;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by AddEndpointFilter.")]
internal sealed class PlatformUserFilter(
    IOptions<TenantResolutionOptions> options
) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        context.HttpContext.User.HasClaim(claim => claim.Type == options.Value.ClaimType)
            ? ValueTask.FromResult<object?>(Problems.Create(
                StatusCodes.Status403Forbidden,
                TenancyProblemCodes.PlatformUserRequired,
                "The signed-in user belongs to a tenant; this is for users of the platform."))
            : next(context);
}
