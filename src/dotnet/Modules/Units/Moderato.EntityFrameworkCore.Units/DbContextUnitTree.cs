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
    private static readonly MethodInfo QueryMethod = typeof(DbContextUnitTree<TDbContext>)
        .GetMethod(nameof(Query), BindingFlags.NonPublic | BindingFlags.Static)!;

    public async ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken)
    {
        if (FindKnown(out var key) is { } known)
            return known;

        var generation = cache.Generation;
        var units = new List<UnitNode>();
        foreach (var (unitType, query) in Queries())
        {
            await foreach (var row in query.AsAsyncEnumerable().WithCancellation(cancellationToken)
                .ConfigureAwait(false))
            {
                units.Add(row.ToNode(unitType));
            }
        }

        return Keep(key, units, generation);
    }

    public UnitTree GetNow()
    {
        if (FindKnown(out var key) is { } known)
            return known;

        var generation = cache.Generation;
        var units = new List<UnitNode>();
        foreach (var (unitType, query) in Queries())
            units.AddRange(query.AsEnumerable().Select(row => row.ToNode(unitType)));

        return Keep(key, units, generation);
    }

    public void Evict() => cache.Evict();

    private UnitTree? FindKnown(out Guid key)
    {
        var tenantId = (db as ITenantIsolatedDbContext)?.TenantIsolation.TenantId;
        key = tenantId?.Value ?? Guid.Empty;
        return db is ITenantIsolatedDbContext && tenantId is null ? UnitTree.Empty : cache.Find(key);
    }

    private UnitTree Keep(Guid key, List<UnitNode> units, long generation)
    {
        var tree = new UnitTree(units);
        cache.Keep(key, tree, generation);
        return tree;
    }

    private IEnumerable<(Type UnitType, IQueryable<UnitRow> Query)> Queries() => db.Model.GetEntityTypes()
        .Where(entityType => entityType.IsUnit())
        .Select(unit => (
            unit.ClrType,
            (IQueryable<UnitRow>)QueryMethod.MakeGenericMethod(unit.ClrType).Invoke(null, [db])!));

    private static IQueryable<UnitRow> Query<TUnit>(TDbContext db)
        where TUnit : Unit
    {
        var units = db.Set<TUnit>().AsNoTracking();
        return UnitTypes.ParentOf(typeof(TUnit)) is null
            ? units.Select(unit => new UnitRow
            {
                Id = unit.Id,
                Slug = unit.Slug,
                Name = unit.Name,
                IsArchived = unit.ArchivedAt != null,
                FormerSlugs = EF.Property<string?>(unit, UnitOwnership.FormerSlugsProperty),
            })
            : units.Select(unit => new UnitRow
            {
                Id = unit.Id,
                ParentId = EF.Property<UnitId>(unit, UnitOwnership.ParentIdProperty),
                Slug = unit.Slug,
                Name = unit.Name,
                IsArchived = unit.ArchivedAt != null,
                FormerSlugs = EF.Property<string?>(unit, UnitOwnership.FormerSlugsProperty),
            });
    }

    private sealed class UnitRow
    {
        public required UnitId Id { get; init; }

        public UnitId? ParentId { get; init; }

        public required UnitSlug Slug { get; init; }

        public required string Name { get; init; }

        public required bool IsArchived { get; init; }

        public required string? FormerSlugs { get; init; }

        public UnitNode ToNode(Type unitType) => new(unitType, Id, ParentId)
        {
            Slug = Slug,
            Name = Name,
            IsArchived = IsArchived,
            FormerSlugs = UnitFormerSlugs.Read(FormerSlugs),
        };
    }
}
