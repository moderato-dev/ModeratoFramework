using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.Authorization;
using Moderato.Units.Abstractions;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// Permission = policy: a module declares its permissions explicitly; each becomes an authorization policy.
/// </summary>
public static class PermissionServiceCollectionExtensions
{
    /// <summary>Declares one policy per permission, named after it: an authenticated user with a
    /// <see cref="PermissionOptions.ClaimType"/> claim of that value. Call it in the module's <c>Install</c>; repeats
    /// are fine, and a policy the app defines under the same name is kept. Also adds the default
    /// <see cref="IUnitAccess"/>: a permission counts for every unit.</summary>
    /// <exception cref="ArgumentException">A permission is empty or blank.</exception>
    public static IServiceCollection AddPermissions(
        this IServiceCollection services,
        params IEnumerable<string> permissions)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(permissions);
        var declared = permissions.ToList();
        foreach (var permission in declared)
            ArgumentException.ThrowIfNullOrWhiteSpace(permission, nameof(permissions));

        // not AddAuthorization: a worker host has no endpoints; the web host adds the policy evaluator
        services.AddAuthorizationCore();
        services.AddSystemActorAuthorization();
        services.AddAnyPermissionHandler();
        services.TryAddScoped<IUnitAccess, PermissionUnitAccess>();
        services.Configure<PermissionOptions>(options => options.Add(declared));
        if (services.All(service => service.ServiceType != typeof(PermissionPolicies)))
        {
            services.AddSingleton(
                provider => new PermissionPolicies(provider.GetRequiredService<IOptions<PermissionOptions>>()));
            services.AddSingleton<IConfigureOptions<AuthorizationOptions>>(
                provider => provider.GetRequiredService<PermissionPolicies>());
        }

        return services;
    }
}
