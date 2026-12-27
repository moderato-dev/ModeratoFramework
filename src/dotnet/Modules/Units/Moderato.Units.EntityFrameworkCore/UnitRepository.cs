using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Units.EntityFrameworkCore;

// The DbContext and the choice of AddUnitTree: an open generic registration cannot name the DbContext itself.
internal sealed record UnitStore(DbContext Db, FormerSlugPolicy? FormerSlugs);

[SuppressMessage("Performance", "CA1812", Justification = "The container creates it, as an open generic.")]
internal sealed class UnitRepository<TUnit>(
    UnitStore store,
    IUnitTree tree,
    TimeProvider time
) : IUnitRepository<TUnit>
    where TUnit : Unit
{
    private static readonly Type? ParentType = UnitTypes.ParentOf(typeof(TUnit));

    private readonly DbContext _db = store.Db;

    public async Task<TUnit?> GetAsync(UnitId id, CancellationToken cancellationToken)
    {
        var units = await tree.GetAsync(cancellationToken).ConfigureAwait(false);
        if (units.Find(id) is not { } node || node.UnitType != typeof(TUnit))
            return null;

        var unit = await _db.FindAsync<TUnit>([id], cancellationToken).ConfigureAwait(false);
        if (unit is null)
            return null;

        unit.ArchivedParentId = node.ParentId is { } parentId && units.IsArchived(parentId) ? parentId : null;
        return unit;
    }

    public Task<bool> SlugExistsAsync(UnitSlug slug, CancellationToken cancellationToken)
    {
        if (ParentType is not null)
        {
            throw new InvalidOperationException(
                $"The slug of a {typeof(TUnit).Name} is unique within its {ParentType.Name}: use "
                + "SlugExistsBelowAsync(parentId, slug).");
        }

        return IsTakenAsync(parentId: null, slug, self: null, cancellationToken);
    }

    public Task<bool> SlugExistsBelowAsync(UnitId parentId, UnitSlug slug, CancellationToken cancellationToken)
    {
        if (ParentType is null)
        {
            throw new InvalidOperationException(
                $"A {typeof(TUnit).Name} has no unit above it: use SlugExistsAsync(slug).");
        }

        return IsTakenAsync(parentId, slug, self: null, cancellationToken);
    }

    public Task<bool> SlugExistsBesideAsync(TUnit unit, UnitSlug slug, CancellationToken cancellationToken) =>
        IsTakenAsync(ParentOf(unit), slug, unit.Id, cancellationToken);

    public async Task<Result<UnitSlugTakenError>> AddAsync(TUnit unit, CancellationToken cancellationToken)
    {
        var entry = _db.Entry(unit);
        entry.State = EntityState.Added;
        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            entry.State = EntityState.Detached;
            if (await IsTakenAsync(ParentOf(unit), unit.Slug, unit.Id, cancellationToken).ConfigureAwait(false))
                return new UnitSlugTakenError(unit.Slug);

            throw;
        }

        return Result.Ok();
    }

    public async Task<Result<SaveUnitError>> SaveAsync(TUnit unit, CancellationToken cancellationToken)
    {
        var entry = _db.Entry(unit);
        var oldSlug = entry.Property(stored => stored.Slug).OriginalValue;
        if (oldSlug != unit.Slug)
        {
            var former = entry.Property<string?>(UnitOwnership.FormerSlugsProperty);
            former.CurrentValue = UnitFormerSlugs.Write(
                Retire(UnitFormerSlugs.Read(former.CurrentValue), oldSlug, unit.Slug));
        }

        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            entry.State = EntityState.Detached;
            return new ConcurrencyConflictError();
        }
        catch (DbUpdateException)
        {
            entry.State = EntityState.Detached;
            if (await IsTakenAsync(ParentOf(unit), unit.Slug, unit.Id, cancellationToken).ConfigureAwait(false))
                return new UnitSlugTakenError(unit.Slug);

            throw;
        }

        return Result.Ok();
    }

    private UnitId? ParentOf(TUnit unit) => ParentType is null
        ? null
        : _db.Entry(unit).Property<UnitId>(UnitOwnership.ParentIdProperty).CurrentValue;

    private List<FormerUnitSlug> Retire(IReadOnlyList<FormerUnitSlug> former, UnitSlug old, UnitSlug current)
    {
        var policy = store.FormerSlugs ?? throw new InvalidOperationException(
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
        UnitId? parentId,
        UnitSlug slug,
        UnitId? self,
        CancellationToken cancellationToken)
    {
        var siblings = _db.Set<TUnit>().AsNoTracking();
        if (self is { } own)
            siblings = siblings.Where(unit => unit.Id != own);
        if (parentId is { } parent)
            siblings = siblings.Where(unit => EF.Property<UnitId>(unit, UnitOwnership.ParentIdProperty) == parent);

        var holders = await siblings
            .Where(unit => unit.Slug == slug
                || EF.Property<string?>(unit, UnitOwnership.FormerSlugsProperty) != null)
            .Select(unit => new { unit.Slug, Former = EF.Property<string?>(unit, UnitOwnership.FormerSlugsProperty) })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var now = time.GetUtcNow();
        return holders.Exists(holder => holder.Slug == slug || UnitFormerSlugs.Read(holder.Former).Any(
            former => former.Slug == slug && !(former.FreeFrom <= now)));
    }
}
