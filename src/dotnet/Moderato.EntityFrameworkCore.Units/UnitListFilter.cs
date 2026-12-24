using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units;

// A unit a row stores: the unit type and the property that holds its key.
internal sealed record StoredUnit(Type UnitType, string Property);

// ADR-0061: IN lists on the keys the row stores, own unit first; never a subquery on the assignments per row.
internal sealed class UnitListFilter<TRow>(
    IReadOnlyList<StoredUnit> stored,
    VisibleUnits visible,
    bool includeArchived = false
)
    where TRow : class
{
    // Above this a list is a question on the higher unit: the row must store it.
    private const int MaxExpandedUnits = 1000;

    private readonly StoredUnit _own = stored[0];
    private readonly StoredUnit _highest = stored[^1];

    // The visible rows, below the higher unit when given; null = no filter needed.
    public Expression<Func<TRow, bool>>? Build(UnitNode? higher = null)
    {
        var rows = BuildVisible(higher);
        return Active(higher) is not { } active ? rows
            : rows is null ? active
            : Combine(rows, active, Expression.AndAlso);
    }

    // An archived unit is hidden, with everything below it; someone who opened the archived unit itself sees its rows.
    private Expression<Func<TRow, bool>>? Active(UnitNode? higher)
    {
        var tree = visible.Tree;
        if (includeArchived || (higher is not null && tree.IsArchived(higher.Id)))
            return null;

        var archived = tree.Units
            .Where(unit => unit.UnitType == _own.UnitType && tree.IsArchived(unit.Id)
                && (higher is null || tree.IsAtOrBelow(unit.Id, higher.Id)))
            .Select(unit => unit.Id)
            .OrderBy(id => id.Value)
            .ToArray();
        return archived.Length == 0
            ? null
            : row => !archived.Contains(EF.Property<UnitId>(row, _own.Property));
    }

    private Expression<Func<TRow, bool>>? BuildVisible(UnitNode? higher)
    {
        if (visible.IsEverywhere || (higher is not null && visible.ContainsWithBelow(higher.Id)))
            return higher is null ? null : InUnit(higher);

        var mine = Visible(higher);
        return higher is not null && stored.Any(key => key.UnitType == higher.UnitType)
            ? Combine(InUnit(higher), mine, Expression.AndAlso)
            : mine;
    }

    private Expression<Func<TRow, bool>> InUnit(UnitNode unit)
    {
        var ids = new Dictionary<StoredUnit, HashSet<UnitId>>();
        Add(ids, unit);
        return In(ids);
    }

    private Expression<Func<TRow, bool>> Visible(UnitNode? higher)
    {
        var tree = visible.Tree;
        var ids = new Dictionary<StoredUnit, HashSet<UnitId>>();
        foreach (var id in visible.WithBelow.Where(IsInReach))
            Add(ids, tree.Find(id)!);

        foreach (var id in visible.ThisLevelOnly.Where(IsInReach))
        {
            if (tree.Find(id)!.UnitType == _own.UnitType)
                Of(ids, _own).Add(id);
        }

        return In(ids);

        bool IsInReach(UnitId id) => higher is null || tree.IsAtOrBelow(id, higher.Id);
    }

    private void Add(Dictionary<StoredUnit, HashSet<UnitId>> ids, UnitNode unit)
    {
        if (stored.FirstOrDefault(key => key.UnitType == unit.UnitType) is { } key)
        {
            Of(ids, key).Add(unit.Id);
            return;
        }

        // A unit above what the row stores: the units below it on the highest level the row does store.
        if (!UnitTypes.Above(_own.UnitType).Contains(unit.UnitType))
            return;

        var expanded = Of(ids, _highest);
        expanded.UnionWith(visible.Tree.Below(unit.Id)
            .Where(below => below.UnitType == _highest.UnitType)
            .Select(below => below.Id));
        if (expanded.Count > MaxExpandedUnits)
        {
            throw new InvalidOperationException(
                $"A list of {typeof(TRow).Name} rows over a {unit.UnitType.Name} covers {expanded.Count} "
                + $"{_highest.UnitType.Name} units; at most {MaxExpandedUnits} can be listed that way. Store the "
                + $"{unit.UnitType.Name} on the row: IsOwnedBy<{_own.UnitType.Name}>()"
                + $".WithHigherUnitsUpTo<{unit.UnitType.Name}>().");
        }
    }

    private static HashSet<UnitId> Of(Dictionary<StoredUnit, HashSet<UnitId>> ids, StoredUnit key)
    {
        if (!ids.TryGetValue(key, out var units))
            ids[key] = units = [];

        return units;
    }

    private static Expression<Func<TRow, bool>> In(Dictionary<StoredUnit, HashSet<UnitId>> ids) =>
        ids.Count == 0
            ? row => false
            : ids.Select(level => In(level.Key.Property, [.. level.Value.OrderBy(id => id.Value)]))
                .Aggregate((left, right) => Combine(left, right, Expression.OrElse));

    private static Expression<Func<TRow, bool>> In(string property, UnitId[] ids)
    {
        if (ids is not [var single])
            return row => ids.Contains(EF.Property<UnitId>(row, property));

        return row => EF.Property<UnitId>(row, property) == single;
    }

    private static Expression<Func<TRow, bool>> Combine(
        Expression<Func<TRow, bool>> left,
        Expression<Func<TRow, bool>> right,
        Func<Expression, Expression, BinaryExpression> combine) =>
        Expression.Lambda<Func<TRow, bool>>(
            combine(left.Body, new Replace(right.Parameters[0], left.Parameters[0]).Visit(right.Body)),
            left.Parameters);

    private sealed class Replace(
        ParameterExpression from,
        ParameterExpression to
    ) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }
}
