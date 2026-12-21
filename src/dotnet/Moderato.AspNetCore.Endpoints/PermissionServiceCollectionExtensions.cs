using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// Permission = policy: a module declares its permissions explicitly; each becomes an authorization policy.
/// </summary>
public static class PermissionServiceCollectionExtensions
{
    /// <summary>
    /// Declares <paramref name="permissions"/>: one policy per permission, named after it, requiring an authenticated
    /// user with a <see cref="PermissionOptions.ClaimType"/> claim of that value. Endpoints use
    /// <c>.RequireAuthorization(BankingPermissions.AccountsOpen)</c>. Call it in the module's <c>Install</c>; repeats
    /// and duplicates across modules are fine. A policy the app defines itself under the same name is kept.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="permissions">The permissions, e.g. <c>BankingPermissions.All</c>.</param>
    /// <returns>The same services, for chaining.</returns>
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
        services.AddAnyPermissionHandler();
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
