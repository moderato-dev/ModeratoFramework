using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units;

/// <summary>Queries over several units, always together with what the user may see (ADR-0061).</summary>
public static partial class UnitQueries
{
    /// <summary>The units the user may see, e.g. the workspaces with at least read: <c>db.Workspaces.WhereVisible(
    /// await access.GetAsync(permission, ct))</c>. The app chooses the permission.</summary>
    /// <typeparam name="TUnit">The unit type.</typeparam>
    /// <param name="units">The units.</param>
    /// <param name="visible">Where the user has the permission.</param>
    /// <param name="includeArchived">Also the archived units, for the screen that restores them; they are hidden
    /// otherwise.</param>
    public static IQueryable<TUnit> WhereVisible<TUnit>(
        this IQueryable<TUnit> units,
        VisibleUnits visible,
        bool includeArchived = false)
        where TUnit : Unit
    {
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(visible);
        var filter = new UnitListFilter<TUnit>(StoredUnitsOf(typeof(TUnit)), visible, includeArchived).Build();
        return filter is null ? units : units.Where(filter);
    }

    private static IReadOnlyList<StoredUnit> StoredUnitsOf(Type unitType)
    {
        var own = new StoredUnit(unitType, nameof(Unit.Id));
        return UnitTypes.ParentOf(unitType) is { } parent
            ? [own, new StoredUnit(parent, UnitOwnership.ParentIdProperty)]
            : [own];
    }
}
