using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units;

public static partial class UnitQueries
{
    /// <summary>The rows of every unit of the tenant (or app) that the user may see. Read-only and untracked; the
    /// tenant filter stays. For a scope without a unit; inside a unit use <c>visible.Below&lt;THigher&gt;()</c>.
    /// </summary>
    /// <param name="rows">The rows of an entity with <c>IsOwnedBy&lt;TUnit&gt;()</c>.</param>
    /// <param name="visible">Where the user has the permission of this list (<see cref="IUnitAccess"/>).</param>
    public static IQueryable<TRow> AcrossUnits<TRow>(this DbSet<TRow> rows, VisibleUnits visible)
        where TRow : class
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(visible);
        if (IsolationOf(rows).Path is { } path)
        {
            throw new InvalidOperationException(
                $"This scope is in {path}: list the rows below its unit, AcrossUnits(visible.Below<TUnit>()). A list "
                + "over the whole tenant runs in a scope without a unit.");
        }

        return Widen(rows, visible, higher: null);
    }

    /// <summary>The rows of the units below the scope's <typeparamref name="THigher"/> that the user may see.
    /// Read-only and untracked; the tenant filter stays. The scope needs no lower unit.</summary>
    /// <param name="rows">The rows of an entity owned by a unit type below <typeparamref name="THigher"/>.</param>
    /// <param name="visible">Where the user has the permission: <c>visible.Below&lt;Region&gt;()</c>.</param>
    public static IQueryable<TRow> AcrossUnits<TRow, THigher>(
        this DbSet<TRow> rows,
        VisibleUnitsBelow<THigher> visible)
        where TRow : class
        where THigher : Unit
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(visible);
        return Widen(rows, visible.Visible, new UnitNode(
            typeof(THigher),
            IsolationOf(rows).Required(typeof(THigher)),
            ParentId: null));
    }

    private static IQueryable<TRow> Widen<TRow>(DbSet<TRow> rows, VisibleUnits visible, UnitNode? higher)
        where TRow : class
    {
        var entityType = rows.EntityType.GetRootType();
        var stored = entityType.StoredUnits();
        if (stored.Count == 0 || (higher is not null && !UnitTypes.Above(stored[0]).Contains(higher.UnitType)))
        {
            throw new InvalidOperationException(
                $"{entityType.DisplayName()} is not owned by a unit type"
                + $"{(higher is null ? "" : $" below {higher.UnitType.Name}")}: there is no list over units.");
        }

        var filter = new UnitListFilter<TRow>(
            [.. stored.Select(unitType => new StoredUnit(unitType, UnitOwnership.KeyOf(unitType)))],
            visible).Build(higher);
        var widened = rows.IgnoreQueryFilters(WidenedUnitFilter.Of(entityType)).AsNoTracking();
        return filter is null ? widened : widened.Where(filter);
    }

    private static UnitIsolation IsolationOf<TRow>(DbSet<TRow> rows)
        where TRow : class =>
        (rows.GetService<ICurrentDbContext>().Context as IUnitIsolatedDbContext)?.UnitIsolation
        ?? throw new InvalidOperationException(
            $"{typeof(TRow).Name} is not stored per unit: its DbContext does not implement "
            + $"{nameof(IUnitIsolatedDbContext)}.");
}
