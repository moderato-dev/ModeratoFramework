using Moderato.Units.Primitives;

namespace Moderato.Units.Abstractions;

/// <summary>One stored unit.</summary>
/// <param name="UnitType">Its unit type.</param>
/// <param name="Id">Its key.</param>
/// <param name="ParentId">The unit one level higher; <see langword="null"/> on the highest level.</param>
public sealed record UnitNode(Type UnitType, UnitId Id, UnitId? ParentId)
{
    /// <summary>The readable name in URLs.</summary>
    public UnitSlug Slug { get; init; }

    /// <summary>The name people read.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Whether the unit itself is archived; a unit below an archived one is archived too
    /// (<see cref="UnitTree.IsArchived"/>).</summary>
    public bool IsArchived { get; init; }

    /// <summary>The slugs of before a rename that still lead here.</summary>
    public IReadOnlyList<FormerUnitSlug> FormerSlugs { get; init; } = [];
}

/// <summary>A slug a unit had before a rename.</summary>
/// <param name="Slug">The slug.</param>
/// <param name="FreeFrom">From when another unit can take it; <see langword="null"/>: never.</param>
public sealed record FormerUnitSlug(UnitSlug Slug, DateTimeOffset? FreeFrom);

/// <summary>Every unit of the tenant (or the app) at one moment: which exist and which are below each other.</summary>
public sealed class UnitTree
{
    private readonly Dictionary<UnitId, UnitNode> _units;
    private readonly ILookup<UnitId, UnitNode> _children;

    /// <summary>Creates the tree.</summary>
    /// <param name="units">The units, in any order.</param>
    public UnitTree(IEnumerable<UnitNode> units)
    {
        ArgumentNullException.ThrowIfNull(units);
        _units = units.ToDictionary(unit => unit.Id);
        _children = _units.Values.Where(unit => unit.ParentId is not null).ToLookup(unit => unit.ParentId!.Value);
    }

    /// <summary>A tree without units.</summary>
    public static UnitTree Empty { get; } = new([]);

    /// <summary>Every unit, in no order.</summary>
    public IReadOnlyCollection<UnitNode> All => _units.Values;

    /// <summary>The unit; <see langword="null"/> when it does not exist here.</summary>
    public UnitNode? Find(UnitId id) => _units.GetValueOrDefault(id);

    /// <summary>The unit with this slug, else the one that still holds it after a rename.</summary>
    /// <param name="unitType">The unit type.</param>
    /// <param name="parentId">The unit one level higher; <see langword="null"/> on the highest level.</param>
    /// <param name="slug">The slug.</param>
    /// <param name="now">The current time: a former slug can expire.</param>
    public UnitNode? FindBySlug(Type unitType, UnitId? parentId, UnitSlug slug, DateTimeOffset now)
    {
        var siblings = (parentId is { } parent ? _children[parent] : _units.Values.Where(unit => unit.ParentId is null))
            .Where(unit => unit.UnitType == unitType)
            .ToList();
        return siblings.Find(unit => unit.Slug == slug)
            ?? siblings.Find(unit => unit.FormerSlugs.Any(
                former => former.Slug == slug && !(former.FreeFrom <= now)));
    }

    /// <summary>Whether the unit, or a unit above it, is archived: read-only and hidden.</summary>
    public bool IsArchived(UnitId id) => WithAbove(id).Any(unit => unit.IsArchived);

    /// <summary>The unit and every unit above it, nearest first; empty when it does not exist here.</summary>
    public IReadOnlyList<UnitNode> WithAbove(UnitId id)
    {
        var path = new List<UnitNode>();
        for (var unit = Find(id); unit is not null; unit = unit.ParentId is { } parent ? Find(parent) : null)
            path.Add(unit);

        return path;
    }

    /// <summary>Every unit below this one, on every lower level.</summary>
    public IEnumerable<UnitNode> Below(UnitId id) =>
        _children[id].SelectMany(child => Below(child.Id).Prepend(child));

    /// <summary>Every unit, in no order.</summary>
    public IReadOnlyCollection<UnitNode> Units => _units.Values;

    /// <summary>Whether the unit exists here and is <paramref name="higher"/>, or below it.</summary>
    public bool IsAtOrBelow(UnitId id, UnitId higher) => WithAbove(id).Any(unit => unit.Id == higher);
}
