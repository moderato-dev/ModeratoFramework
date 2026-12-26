using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Units;
using Moderato.Context;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.AuthorizationServer.Management;

// The units of a tenant, in a scope of that tenant: /account and the platform lists run in host scope, where a
// tenant-isolated unit tree is empty.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class UnitsOfKeys(
    IServiceScopeFactory scopes,
    IServiceProvider services,
    ICurrentUser currentUser
)
{
    // Only units the user may see: the list permission of the unit type, nothing for a type without one.
    public async Task<PersonalKeyUnitOption[]> VisibleAsync(TenantId? tenant, CancellationToken ct)
    {
        if (!PersonalKeyUnits.AreRegistered(services))
            return [];

        await using var scope = Open(tenant);
        if (scope.ServiceProvider.GetService<IUnitTree>() is not { } units
            || scope.ServiceProvider.GetService<IUnitAccess>() is not { } access)
            return [];

        var options = scope.ServiceProvider.GetRequiredService<IOptions<UnitResolutionOptions>>().Value;
        var tree = await units.GetAsync(ct);
        var found = new List<PersonalKeyUnitOption>();
        foreach (var type in tree.All.Select(unit => unit.UnitType).Distinct())
        {
            if (options.ListPermissionOf(type) is not { } permission)
                continue;

            var visible = await access.GetAsync(permission, ct);
            found.AddRange(tree.All
                .Where(unit => unit.UnitType == type && !tree.IsArchived(unit.Id) && visible.Contains(unit.Id))
                .Select(unit => new PersonalKeyUnitOption { UnitId = unit.Id.Value, Name = unit.Name }));
        }

        return [.. found.OrderBy(unit => unit.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    // Looked up only in the tenants of the key itself.
    public async Task<IReadOnlyDictionary<UnitId, string>> NamesAsync(
        IEnumerable<PersonalKeyInfo> keys,
        CancellationToken ct)
    {
        var names = new Dictionary<UnitId, string>();
        var wanted = keys
            .Where(key => key.Units.Count > 0)
            .SelectMany(key => key.Tenants.Count > 0 ? key.Tenants.Select(id => (TenantId?)id) : [null],
                (key, tenant) => (Tenant: tenant, key.Units))
            .GroupBy(key => key.Tenant, key => key.Units);
        foreach (var ofTenant in wanted)
        {
            await using var scope = Open(ofTenant.Key);
            if (scope.ServiceProvider.GetService<IUnitTree>() is not { } units)
                return names;

            var tree = await units.GetAsync(ct);
            foreach (var id in ofTenant.SelectMany(ids => ids))
            {
                if (tree.Find(id) is { } unit)
                    names[id] = unit.Name;
            }
        }

        return names;
    }

    private AsyncServiceScope Open(TenantId? tenant)
    {
        var scope = scopes.CreateAsyncScope();
        if (tenant is { } id)
            scope.ServiceProvider.GetService<TenantContextAccessor>()?.Set(id);
        if (currentUser.UserId is { } userId)
            scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(userId, currentUser.Principal);
        return scope;
    }
}
