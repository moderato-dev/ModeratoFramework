using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Units;
using Moderato.Units.Abstractions;

namespace Moderato.AspNetCore.Endpoints;

// The claim, as RequireClaim; a request in a unit asks the roles on that unit instead (ADR-0061).
internal sealed class PermissionRequirement(
    PermissionOptions options,
    string permission
) : ClaimsAuthorizationRequirement(options.ClaimType, [permission]),
    IPermissionsRequirement
{
    public IReadOnlyList<string> Permissions { get; } = [permission];

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ClaimsAuthorizationRequirement requirement)
    {
        if (options.ServicesOf(context.Resource) is not { } services
            || services.GetService<IUnitContext>()?.Path is not { } path)
        {
            await base.HandleRequirementAsync(context, requirement);
            return;
        }

        var visible = await services.GetRequiredService<IUnitAccess>().GetAsync(
            permission,
            (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None);
        if (visible.Contains(path.Units[^1].Value))
            context.Succeed(requirement);
    }
}
