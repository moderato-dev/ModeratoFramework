using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Infrastructure.Database;

// Only tenants that exist are kept, so a made-up id or slug cannot fill the memory.
internal sealed class DatabaseTenantCatalog(
    IServiceScopeFactory scopes,
    TimeProvider time
) : ITenantCatalog
{
    // A change on another instance is seen within this time; on this instance at once (Evict).
    internal static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(1);

    private readonly ConcurrentDictionary<TenantId, Entry<TenantInfo>> _tenants = new();
    private readonly ConcurrentDictionary<TenantSlug, Entry<TenantId>> _slugs = new();
    private long _generation;

    public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
        QueryAsync<IReadOnlyList<TenantInfo>>(async db =>
        {
            var tenants = await Infos(db.Tenants).ToListAsync(cancellationToken).ConfigureAwait(false);
            return [.. tenants.OrderBy(tenant => tenant.Id.Value)];
        });

    public async Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken)
    {
        if (TryGet(_tenants, tenantId, out var known))
            return known;

        var generation = Volatile.Read(ref _generation);
        var tenant = await QueryAsync(
            db => Infos(db.Tenants.Where(t => t.Id == tenantId)).SingleOrDefaultAsync(
                cancellationToken)).ConfigureAwait(false);
        Keep(_tenants, tenantId, tenant, generation);
        return tenant;
    }

    public async Task<TenantInfo?> FindBySlugAsync(TenantSlug slug, CancellationToken cancellationToken)
    {
        if (!TryGet(_slugs, slug, out var tenantId))
        {
            var generation = Volatile.Read(ref _generation);
            var now = time.GetUtcNow();
            var claim = await QueryAsync(
                db => db.SlugClaims.AsNoTracking().SingleOrDefaultAsync(
                    c => c.Slug == slug && (c.FreeFrom == null || c.FreeFrom > now),
                    cancellationToken)).ConfigureAwait(false);
            if (claim is null)
                return null;

            tenantId = claim.TenantId;
            Keep(_slugs, slug, tenantId, generation);
        }

        return await FindAsync(tenantId, cancellationToken).ConfigureAwait(false);
    }

    public void Evict(TenantId tenantId)
    {
        Interlocked.Increment(ref _generation);
        _tenants.TryRemove(tenantId, out _);
        _slugs.Clear();
    }

    private static IQueryable<TenantInfo> Infos(IQueryable<Domain.Tenant> tenants) =>
        tenants.AsNoTracking().Select(t => new TenantInfo(t.Id, t.Slug, t.Name) { Status = t.Status });

    // An own scope: the caller may run other work on its own DbContext at the same time.
    private async Task<T> QueryAsync<T>(Func<TenantsDbContext, Task<T>> query)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
            return await query(scope.ServiceProvider.GetRequiredService<TenantsDbContext>()).ConfigureAwait(false);
    }

    private bool TryGet<TKey, TValue>(
        ConcurrentDictionary<TKey, Entry<TValue>> entries,
        TKey key,
        [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out TValue value)
        where TKey : notnull
    {
        if (entries.TryGetValue(key, out var entry) && time.GetElapsedTime(entry.LoadedAt) < MaxAge)
        {
            value = entry.Value;
            return true;
        }

        value = default;
        return false;
    }

    // What was read before a change must not come back after it: the generation says whether one happened since.
    private void Keep<TKey, TValue>(
        ConcurrentDictionary<TKey, Entry<TValue>> entries,
        TKey key,
        TValue? value,
        long generation)
        where TKey : notnull
    {
        if (value is null)
        {
            entries.TryRemove(key, out _);
            return;
        }

        var entry = new Entry<TValue>(value, time.GetTimestamp());
        entries[key] = entry;
        if (generation != Volatile.Read(ref _generation))
            entries.TryRemove(KeyValuePair.Create(key, entry));
    }

    private sealed record Entry<T>(T Value, long LoadedAt);
}
