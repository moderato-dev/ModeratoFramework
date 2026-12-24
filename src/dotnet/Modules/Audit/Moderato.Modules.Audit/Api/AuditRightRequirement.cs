using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Moderato.Modules.Audit.Application;

namespace Moderato.Modules.Audit.Api;

internal static class AuditRightEndpointExtensions
{
    // At least one audit right, for the whole tenant or on one unit.
    public static RouteHandlerBuilder RequireAuditRight(this RouteHandlerBuilder builder) =>
        builder.RequireAuthorization(new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new AuditRightRequirement())
            .Build());
}

internal sealed class AuditRightRequirement : IAuthorizationRequirement;

internal sealed class AuditRightHandler(
    AuditRightsReader rights
) : AuthorizationHandler<AuditRightRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AuditRightRequirement requirement)
    {
        var cancellationToken = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        if (context.User.Identity?.IsAuthenticated == true
            && !(await rights.GetAsync(context.User, cancellationToken).ConfigureAwait(false)).IsNone)
            context.Succeed(requirement);
    }
}
