using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units;

// Every unit type the DbContext maps with IsUnit().
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class DbContextUnitTree<TDbContext>(
    TDbContext db,
    UnitTreeCache cache
) : IUnitTree
    where TDbContext : DbContext
{
    private static readonly MethodInfo LoadMethod = typeof(DbContextUnitTree<TDbContext>)
        .GetMethod(nameof(LoadAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    public async ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken)
    {
        var tenantId = (db as ITenantIsolatedDbContext)?.TenantIsolation.TenantId;
        if (db is ITenantIsolatedDbContext && tenantId is null)
            return UnitTree.Empty;

        var key = tenantId?.Value ?? Guid.Empty;
        if (cache.Find(key) is { } known)
            return known;

        var generation = cache.Generation;
        var units = new List<UnitNode>();
        foreach (var unit in db.Model.GetEntityTypes().Where(entityType => entityType.IsUnit()))
        {
            var load = LoadMethod.MakeGenericMethod(unit.ClrType);
            units.AddRange(await ((Task<List<UnitNode>>)load.Invoke(null, [db, cancellationToken])!)
                .ConfigureAwait(false));
        }

        var tree = new UnitTree(units);
        cache.Keep(key, tree, generation);
        return tree;
    }

    public void Evict() => cache.Evict();

    private static async Task<List<UnitNode>> LoadAsync<TUnit>(TDbContext db, CancellationToken cancellationToken)
        where TUnit : Unit
    {
        var units = db.Set<TUnit>().AsNoTracking();
        if (UnitTypes.ParentOf(typeof(TUnit)) is null)
        {
            var ids = await units.Select(unit => unit.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
            return [.. ids.Select(id => new UnitNode(typeof(TUnit), id, ParentId: null))];
        }

        var rows = await units
            .Select(unit => new { unit.Id, ParentId = EF.Property<UnitId>(unit, UnitOwnership.ParentIdProperty) })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return [.. rows.Select(row => new UnitNode(typeof(TUnit), row.Id, row.ParentId))];
    }
}
