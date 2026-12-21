using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Endpoints that several roles may call: any one of the named permissions is enough.</summary>
public static class AnyPermissionEndpointConventionBuilderExtensions
{
    /// <summary>
    /// Requires an authenticated user with at least one of <paramref name="permissions"/> (a
    /// <see cref="PermissionOptions.ClaimType"/> claim of that value): anonymous 401, none of them 403. Two
    /// <c>RequireAuthorization(permission)</c> calls would require both. Object-level checks (the caller's own order)
    /// stay in the handler.
    /// </summary>
    /// <typeparam name="TBuilder">The endpoint or group builder.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <param name="permissions">The permissions, e.g. <c>ReservationsPermissions.OrdersPlace,
    /// ReservationsPermissions.OrdersManage</c>.</param>
    /// <returns>The same builder.</returns>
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

/// <summary>At least one of <see cref="Permissions"/>.</summary>
internal sealed class AnyPermissionRequirement(
    IReadOnlyList<string> permissions
) : IAuthorizationRequirement
{
    public IReadOnlyList<string> Permissions { get; } = permissions;
}

/// <summary>Succeeds when the user carries one of the permissions in the configured claim type.</summary>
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
