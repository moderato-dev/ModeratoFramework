using Moderato.Modules.Identity.Infrastructure.Database;
using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Application;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Identity.Infrastructure;

// The role provider of the database: own roles and their permissions, and the static roles that grant nothing here.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class StoredRoles(
    IdentityModuleDbContext db,
    StoredRolesCache cache,
    ManagedRoles settings,
    KnownRoles staticRoles,
    IServiceProvider services
) : IRoleProvider
{
    private Guid TenantId => services.GetService<ITenantContext>()?.TenantId?.Value ?? Guid.Empty;

    public async ValueTask<IReadOnlyCollection<string>> GetPermissionsAsync(string role, CancellationToken ct) =>
        (await SnapshotAsync(ct)).Permissions.TryGetValue(role, out var permissions) ? permissions : [];

    public async ValueTask<bool> IsRoleDisabledAsync(string role, CancellationToken ct) =>
        !FitsHere(role) || (await SnapshotAsync(ct)).Disabled.Contains(role);

    public void Evict() => cache.Evict(TenantId);

    // A role for a tenant grants nothing to a user of the platform, such as the default role of a first sign-in.
    private bool FitsHere(string role)
    {
        if (services.GetService<ITenantContext>() is not { } tenant
            || staticRoles.All.FirstOrDefault(entry => entry.Name == role) is not { } known)
            return true;

        var here = tenant.TenantId is null ? RoleLevels.App : RoleLevels.Tenant | RoleLevels.Unit;
        return (known.Levels & here) != RoleLevels.None;
    }

    private async ValueTask<RolesSnapshot> SnapshotAsync(CancellationToken ct)
    {
        if (cache.Find(TenantId) is { } known)
            return known;

        var generation = cache.Generation;
        var roles = await db.ManagedRoles.AsNoTracking().ToListAsync(ct);
        var snapshot = new RolesSnapshot(
            roles.Where(role => role.Name is not null && settings.HasOwnRoles).ToDictionary(
                role => role.Key,
                role => role.Permissions,
                StringComparer.Ordinal),
            roles.Where(role => role.IsDisabled).Select(role => role.Key).ToHashSet(StringComparer.Ordinal));
        cache.Keep(TenantId, snapshot, generation);
        return snapshot;
    }
}

internal sealed record RolesSnapshot(
    IReadOnlyDictionary<string, IReadOnlyList<string>> Permissions,
    IReadOnlySet<string> Disabled
);

internal sealed class StoredRolesCache(
    TimeProvider time
)
{
    // A change on another instance is seen within this time; on this instance at once (Evict).
    internal static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(1);

    private readonly ConcurrentDictionary<Guid, Entry> _tenants = new();
    private long _generation;

    public long Generation => Volatile.Read(ref _generation);

    public RolesSnapshot? Find(Guid tenantId) =>
        _tenants.TryGetValue(tenantId, out var entry) && time.GetElapsedTime(entry.LoadedAt) < MaxAge
            ? entry.Roles
            : null;

    // What was read before a change must not come back after it: the generation says whether one happened since.
    public void Keep(Guid tenantId, RolesSnapshot roles, long generation)
    {
        var entry = new Entry(roles, time.GetTimestamp());
        _tenants[tenantId] = entry;
        if (generation != Generation)
            _tenants.TryRemove(KeyValuePair.Create(tenantId, entry));
    }

    public void Evict(Guid tenantId)
    {
        Interlocked.Increment(ref _generation);
        _tenants.TryRemove(tenantId, out _);
    }

    private sealed record Entry(RolesSnapshot Roles, long LoadedAt);
}
