using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Moderato.Results;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units;

internal sealed class DbContextUnits<TDbContext>(
    TDbContext db,
    IUnitTree tree,
    FormerSlugPolicy? formerSlugs,
    TimeProvider time
) : IUnits
    where TDbContext : DbContext
{
    private static readonly MethodInfo SiblingsMethod = typeof(DbContextUnits<TDbContext>)
        .GetMethod(nameof(SiblingsAsync), BindingFlags.NonPublic | BindingFlags.Instance)!;

    public async Task<Result<CreateUnitError>> CreateAsync(Unit unit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (!UnitOwnership.IsValidName(unit.Name))
            return (CreateUnitError)new InvalidUnitNameError();

        var parentType = UnitTypes.ParentOf(unit.GetType());
        var entry = db.Entry(unit);
        var parentId = parentType is null ? (UnitId?)null
            : (UnitId)entry.Property(UnitOwnership.ParentIdProperty).CurrentValue!;
        if (parentId is { } parent)
        {
            var units = await tree.GetAsync(cancellationToken).ConfigureAwait(false);
            if (units.Find(parent)?.UnitType != parentType)
                return (CreateUnitError)new UnitNotFoundError(parent);

            if (units.IsArchived(parent))
                return (CreateUnitError)new UnitArchivedError(parent);
        }

        if (await IsTakenAsync(unit.GetType(), parentId, unit.Slug, unit.Id, cancellationToken).ConfigureAwait(false))
            return (CreateUnitError)new UnitSlugTakenError(unit.Slug);

        entry.Property(nameof(Unit.Name)).CurrentValue = unit.Name.Trim();
        entry.State = EntityState.Added;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            entry.State = EntityState.Detached;
            if (await IsTakenAsync(unit.GetType(), parentId, unit.Slug, unit.Id, cancellationToken)
                .ConfigureAwait(false))
            {
                return (CreateUnitError)new UnitSlugTakenError(unit.Slug);
            }

            throw;
        }

        return new Success();
    }

    public async Task<Result<RenameUnitError>> RenameAsync(
        UnitId id,
        UnitSlug slug,
        string name,
        CancellationToken cancellationToken)
    {
        if (!UnitOwnership.IsValidName(name))
            return (RenameUnitError)new InvalidUnitNameError();

        var units = await tree.GetAsync(cancellationToken).ConfigureAwait(false);
        if (units.Find(id) is not { } node || await FindAsync(node, cancellationToken).ConfigureAwait(false) is not
            { } unit)
        {
            return (RenameUnitError)new UnitNotFoundError(id);
        }

        if (units.IsArchived(id))
            return (RenameUnitError)new UnitArchivedError(id);

        var entry = db.Entry(unit);
        if (unit.Slug != slug)
        {
            if (await IsTakenAsync(node.UnitType, node.ParentId, slug, id, cancellationToken).ConfigureAwait(false))
                return (RenameUnitError)new UnitSlugTakenError(slug);

            var stored = entry.Property(UnitOwnership.FormerSlugsProperty);
            stored.CurrentValue = UnitFormerSlugs.Write(
                Retire(UnitFormerSlugs.Read((string?)stored.CurrentValue), unit.Slug, slug));
            entry.Property(nameof(Unit.Slug)).CurrentValue = slug;
        }

        entry.Property(nameof(Unit.Name)).CurrentValue = name.Trim();
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            entry.State = EntityState.Detached;
            return (RenameUnitError)new ConcurrencyConflictError();
        }
        catch (DbUpdateException)
        {
            entry.State = EntityState.Detached;
            if (await IsTakenAsync(node.UnitType, node.ParentId, slug, id, cancellationToken).ConfigureAwait(false))
                return (RenameUnitError)new UnitSlugTakenError(slug);

            throw;
        }

        return new Success();
    }

    public Task<Result<ChangeUnitStatusError>> ArchiveAsync(UnitId id, CancellationToken cancellationToken) =>
        ChangeStatusAsync(id, time.GetUtcNow(), cancellationToken);

    public Task<Result<ChangeUnitStatusError>> RestoreAsync(UnitId id, CancellationToken cancellationToken) =>
        ChangeStatusAsync(id, archivedAt: null, cancellationToken);

    // Only the unit itself is marked; the units below follow from the tree, so a restore brings back exactly those.
    private async Task<Result<ChangeUnitStatusError>> ChangeStatusAsync(
        UnitId id,
        DateTimeOffset? archivedAt,
        CancellationToken cancellationToken)
    {
        var units = await tree.GetAsync(cancellationToken).ConfigureAwait(false);
        if (units.Find(id) is not { } node || await FindAsync(node, cancellationToken).ConfigureAwait(false) is not
            { } unit)
        {
            return (ChangeUnitStatusError)new UnitNotFoundError(id);
        }

        if (node.ParentId is { } parent && units.IsArchived(parent))
            return (ChangeUnitStatusError)new UnitArchivedError(parent);

        if (unit.ArchivedAt is null == archivedAt is null)
            return new Success();

        var entry = db.Entry(unit);
        entry.Property(nameof(Unit.ArchivedAt)).CurrentValue = archivedAt;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            entry.State = EntityState.Detached;
            return (ChangeUnitStatusError)new ConcurrencyConflictError();
        }

        return new Success();
    }

    private async Task<Unit?> FindAsync(UnitNode node, CancellationToken cancellationToken) =>
        (Unit?)await db.FindAsync(node.UnitType, [node.Id], cancellationToken).ConfigureAwait(false);

    private List<FormerUnitSlug> Retire(IReadOnlyList<FormerUnitSlug> former, UnitSlug old, UnitSlug current)
    {
        var policy = formerSlugs ?? throw new InvalidOperationException(
            "The app does not say what happens to the old slug of a renamed unit. Choose in AddUnitTree<TDbContext>("
            + "units => units...): ReserveOldSlugs(), FreeOldSlugsAfter(period) or FreeOldSlugsAtOnce().");
        var now = time.GetUtcNow();
        var kept = former.Where(slug => slug.Slug != current && slug.Slug != old && !(slug.FreeFrom <= now)).ToList();
        if (policy.IsKept)
            kept.Add(new FormerUnitSlug(old, now + policy.FreeAfter));

        return kept;
    }

    // From the database, not the tree: another instance can have taken it just now.
    private async Task<bool> IsTakenAsync(
        Type unitType,
        UnitId? parentId,
        UnitSlug slug,
        UnitId self,
        CancellationToken cancellationToken)
    {
        var siblings = await ((Task<List<Sibling>>)SiblingsMethod.MakeGenericMethod(unitType)
            .Invoke(this, [parentId, slug, self, cancellationToken])!).ConfigureAwait(false);
        var now = time.GetUtcNow();
        return siblings.Exists(sibling => sibling.Slug == slug || UnitFormerSlugs.Read(sibling.FormerSlugs).Any(
            former => former.Slug == slug && !(former.FreeFrom <= now)));
    }

    private Task<List<Sibling>> SiblingsAsync<TUnit>(
        UnitId? parentId,
        UnitSlug slug,
        UnitId self,
        CancellationToken cancellationToken)
        where TUnit : Unit
    {
        var siblings = db.Set<TUnit>().AsNoTracking().Where(unit => unit.Id != self);
        if (parentId is { } parent)
            siblings = siblings.Where(unit => EF.Property<UnitId>(unit, UnitOwnership.ParentIdProperty) == parent);

        return siblings
            .Where(unit => unit.Slug == slug
                || EF.Property<string?>(unit, UnitOwnership.FormerSlugsProperty) != null)
            .Select(unit => new Sibling(unit.Slug, EF.Property<string?>(unit, UnitOwnership.FormerSlugsProperty)))
            .ToListAsync(cancellationToken);
    }

    private sealed record Sibling(UnitSlug Slug, string? FormerSlugs);
}
