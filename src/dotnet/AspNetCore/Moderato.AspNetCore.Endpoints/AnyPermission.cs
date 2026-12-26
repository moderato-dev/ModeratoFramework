using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Endpoints that several roles may call: any one of the named permissions is enough.</summary>
public static class AnyPermissionEndpointConventionBuilderExtensions
{
    /// <summary>Requires an authenticated user with at least one of <paramref name="permissions"/>: anonymous 401, none
    /// of them 403. Object-level checks (the caller's own order) stay in the handler.</summary>
    /// <exception cref="ArgumentException">No permission, or an empty one.</exception>
    public static TBuilder RequireAnyPermission<TBuilder>(this TBuilder builder, params string[] permissions)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(permissions);
        if (permissions.Length == 0)
            throw new ArgumentException("Name at least one permission.", nameof(permissions));

        foreach (var permission in permissions)
            ArgumentException.ThrowIfNullOrWhiteSpace(permission, nameof(permissions));

        return builder.RequireAuthorization(new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new AnyPermissionRequirement([.. permissions]))
            .Build());
    }

    internal static void AddAnyPermissionHandler(this IServiceCollection services) =>
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IAuthorizationHandler, AnyPermissionHandler>());
}

internal sealed class AnyPermissionRequirement(
    IReadOnlyList<string> permissions
) : IAuthorizationRequirement,
    IPermissionsRequirement
{
    public IReadOnlyList<string> Permissions { get; } = permissions;
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class AnyPermissionHandler(
    IOptions<PermissionOptions> options
) : AuthorizationHandler<AnyPermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AnyPermissionRequirement requirement)
    {
        var claimType = options.Value.ClaimType;
        if (context.User.Claims.Any(
            claim => claim.Type == claimType && requirement.Permissions.Contains(claim.Value, StringComparer.Ordinal)))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
