using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.AuthorizationServer.Management;

// The names of users and tenants, for a page of a list. Users in a scope per tenant: an app can have users per tenant.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class OwnerNames(
    IServiceScopeFactory scopes,
    IServiceProvider services
)
{
    public async Task<IReadOnlyDictionary<Owner, string>> UsersAsync(IEnumerable<Owner> owners, CancellationToken ct)
    {
        var names = new Dictionary<Owner, string>();
        foreach (var ofTenant in owners.Distinct().GroupBy(owner => owner.TenantId))
        {
            await using var scope = scopes.CreateAsyncScope();
            if (TenantId.TryParse(ofTenant.Key, null, out var tenant))
                scope.ServiceProvider.GetService<TenantContextAccessor>()?.Set(tenant);
            var users = scope.ServiceProvider.GetRequiredService<IAppUserStore>();
            foreach (var owner in ofTenant)
            {
                if (AppUserId.TryParse(owner.UserId, CultureInfo.InvariantCulture, out var id)
                    && await users.FindByIdAsync(id, ct) is { } user)
                    names[owner] = user.DisplayName;
            }
        }

        return names;
    }

    public async Task<IReadOnlyDictionary<string, string>> TenantsAsync(
        IEnumerable<string?> tenantIds,
        CancellationToken ct)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (services.GetService<ITenantCatalog>() is not { } catalog)
            return names;

        foreach (var tenantId in tenantIds.OfType<string>().Distinct(StringComparer.Ordinal))
        {
            if (TenantId.TryParse(tenantId, null, out var id) && await catalog.FindAsync(id, ct) is { } tenant)
                names[tenantId] = tenant.Name;
        }

        return names;
    }
}

internal sealed record Owner(string UserId, string? TenantId);
