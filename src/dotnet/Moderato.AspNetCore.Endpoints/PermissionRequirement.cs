using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Units;
using Moderato.Units.Abstractions;

namespace Moderato.AspNetCore.Endpoints;

// The claim, as RequireClaim; a request in a unit asks the roles on that unit instead (ADR-0061).
internal sealed class PermissionRequirement(
    string claimType,
    string permission
) : ClaimsAuthorizationRequirement(claimType, [permission])
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ClaimsAuthorizationRequirement requirement)
    {
        if (context.Resource is not HttpContext http
            || http.RequestServices.GetService<IUnitContext>()?.Path is not { } path)
        {
            await base.HandleRequirementAsync(context, requirement);
            return;
        }

        var visible = await http.RequestServices.GetRequiredService<IUnitAccess>().GetAsync(
            permission,
            http.RequestAborted);
        if (visible.Contains(path.Units[^1].Value))
            context.Succeed(requirement);
    }
}
