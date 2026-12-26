using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Api;

internal static class PermissionOnUnitExtensions
{
    // On the unit the request names (unitId in the route or query); without one, for the tenant (or app).
    public static RouteHandlerBuilder RequirePermissionOnUnit(this RouteHandlerBuilder builder, string permission) =>
        builder.RequireAuthorization(new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionOnUnitRequirement(permission))
            .Build());

    // For the tenant (or app), also behind the address of a unit: a role is there for every unit.
    public static RouteHandlerBuilder RequirePermissionOnTenant(this RouteHandlerBuilder builder, string permission) =>
        builder.RequireAuthorization(new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionOnTenantRequirement(permission))
            .Build());

    // For the tenant (or app), or on at least one unit: the use case limits itself to those units.
    public static RouteHandlerBuilder RequirePermissionOnAnyLevel(
        this RouteHandlerBuilder builder,
        string permission) =>
        builder.RequireAuthorization(new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionOnAnyLevelRequirement(permission))
            .Build());
}

internal sealed record PermissionOnUnitRequirement(string Permission) :
    IAuthorizationRequirement,
    IPermissionsRequirement
{
    public IReadOnlyList<string> Permissions => [Permission];
}

internal sealed record PermissionOnTenantRequirement(string Permission) :
    IAuthorizationRequirement,
    IPermissionsRequirement
{
    public IReadOnlyList<string> Permissions => [Permission];
}

internal sealed record PermissionOnAnyLevelRequirement(string Permission) :
    IAuthorizationRequirement,
    IPermissionsRequirement
{
    public IReadOnlyList<string> Permissions => [Permission];
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class PermissionOnTenantHandler(
    IOptions<PermissionOptions> options
) : AuthorizationHandler<PermissionOnTenantRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionOnTenantRequirement requirement)
    {
        if (context.User.HasClaim(options.Value.ClaimType, requirement.Permission))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class PermissionOnAnyLevelHandler(
    UserReach reach
) : AuthorizationHandler<PermissionOnAnyLevelRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionOnAnyLevelRequirement requirement)
    {
        var cancellation = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        if (await reach.GetAsync(requirement.Permission, cancellation) is null or { Count: > 0 })
            context.Succeed(requirement);
    }
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class PermissionOnUnitHandler(
    IAccessResolver access,
    IOptions<PermissionOptions> options
) : AuthorizationHandler<PermissionOnUnitRequirement>
{
    private const string UnitParameter = "unitId";

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionOnUnitRequirement requirement)
    {
        var isHeld = context.Resource is HttpContext http && Guid.TryParse(Value(http.Request), out var unit)
            ? await IsHeldOnAsync(UnitId.From(unit), requirement.Permission, http.RequestAborted)
            : context.User.HasClaim(options.Value.ClaimType, requirement.Permission);
        if (isHeld)
            context.Succeed(requirement);
    }

    // Everywhere includes a unit that does not exist: the use case answers 404.
    private async Task<bool> IsHeldOnAsync(UnitId unit, string permission, CancellationToken cancellationToken)
    {
        var units = (await access.GetAsync(cancellationToken)).UnitsWith(permission);
        return units.IsEverywhere || units.Contains(unit);
    }

    private static string? Value(HttpRequest request) =>
        request.RouteValues.TryGetValue(UnitParameter, out var value)
            ? value?.ToString()
            : request.Query[UnitParameter];
}
