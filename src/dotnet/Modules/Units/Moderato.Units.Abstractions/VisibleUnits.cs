using Moderato.Units.Primitives;

namespace Moderato.Units.Abstractions;

/// <summary>The units on which the current user has one permission. From <see cref="IUnitAccess"/>, never made by the
/// app itself: lists over several units take it as their filter.</summary>
public sealed class VisibleUnits
{
    private VisibleUnits(
        UnitTree tree,
        bool isEverywhere,
        IEnumerable<UnitId> withBelow,
        IEnumerable<UnitId> thisLevelOnly)
    {
        Tree = tree;
        IsEverywhere = isEverywhere;
        WithBelow = withBelow.Where(id => tree.Find(id) is not null).ToHashSet();
        ThisLevelOnly = thisLevelOnly.Where(id => tree.Find(id) is not null).ToHashSet();
    }

    /// <summary>The permission for the whole tenant (or app): no filter needed.</summary>
    public bool IsEverywhere { get; }

    /// <summary>Whether the user has the permission on no unit at all.</summary>
    public bool IsNone => !IsEverywhere && WithBelow.Count == 0 && ThisLevelOnly.Count == 0;

    /// <summary>The units where a role gives the permission, also for every unit below.</summary>
    public IReadOnlySet<UnitId> WithBelow { get; }

    /// <summary>The units where a role gives the permission, not for the units below.</summary>
    public IReadOnlySet<UnitId> ThisLevelOnly { get; }

    /// <summary>The units these were taken from.</summary>
    public UnitTree Tree { get; }

    /// <summary>Every unit: a permission for the whole tenant (or app).</summary>
    /// <param name="tree">The units.</param>
    public static VisibleUnits Everywhere(UnitTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        return new VisibleUnits(tree, isEverywhere: true, [], []);
    }

    /// <summary>The units on which a role gives the permission; units that no longer exist are left out.</summary>
    /// <param name="tree">The units.</param>
    /// <param name="withBelow">Those where it also counts for the units below.</param>
    /// <param name="thisLevelOnly">Those where it does not.</param>
    public static VisibleUnits Of(
        UnitTree tree,
        IEnumerable<UnitId> withBelow,
        params IEnumerable<UnitId> thisLevelOnly)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(withBelow);
        ArgumentNullException.ThrowIfNull(thisLevelOnly);
        return new VisibleUnits(tree, isEverywhere: false, withBelow, thisLevelOnly);
    }

    /// <summary>Whether the user has the permission on this unit. A unit that does not exist here (another tenant's
    /// too) is never visible.</summary>
    public bool Contains(UnitId id) => ThisLevelOnly.Contains(id) || ContainsWithBelow(id);

    /// <summary>Whether the user has the permission on this unit and on every unit below it, also later ones.</summary>
    public bool ContainsWithBelow(UnitId id) =>
        Tree.WithAbove(id) is { Count: > 0 } path && (IsEverywhere || path.Any(unit => WithBelow.Contains(unit.Id)));

    /// <summary>For a list over one higher unit, the <typeparamref name="THigher"/> of the scope.</summary>
    /// <typeparam name="THigher">The unit type of the higher unit.</typeparam>
    public VisibleUnitsBelow<THigher> Below<THigher>()
        where THigher : Unit => new(this);
}
