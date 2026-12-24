using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Units;

/// <summary>One unit with every unit above it, highest first:
/// <c>UnitPath.Of&lt;Workspace&gt;(workspaceId).Then&lt;Project&gt;(projectId)</c>.</summary>
public abstract class UnitPath
{
    private readonly KeyValuePair<Type, UnitId>[] _units;

    private protected UnitPath(IEnumerable<KeyValuePair<Type, UnitId>> units)
    {
        _units = [.. units];
        if (_units.Any(unit => unit.Value == default))
            throw new ArgumentException("The default unit ID is not a unit.", nameof(units));
    }

    /// <summary>The units, highest first; the last one is the unit itself.</summary>
    public IReadOnlyList<KeyValuePair<Type, UnitId>> Units => _units;

    /// <summary>Starts a path at the highest level.</summary>
    /// <typeparam name="TUnit">A unit type without a parent type.</typeparam>
    /// <param name="id">The unit.</param>
    /// <exception cref="ArgumentException">The unit type has a parent type, or the ID is
    /// <see langword="default"/>.</exception>
    public static UnitPath<TUnit> Of<TUnit>(UnitId id)
        where TUnit : Unit =>
        UnitTypes.ParentOf(typeof(TUnit)) is { } parent
            ? throw new ArgumentException(
                $"{typeof(TUnit).Name} is below {parent.Name}: start at the highest level, then "
                + $".Then<{typeof(TUnit).Name}>(id).",
                nameof(id))
            : new UnitPath<TUnit>([new(typeof(TUnit), id)]);

    /// <summary>The path of a stored unit; <see langword="null"/> when it does not exist here.</summary>
    /// <param name="tree">The units of the tenant (or app).</param>
    /// <param name="id">The unit.</param>
    public static UnitPath? Find(UnitTree tree, UnitId id)
    {
        ArgumentNullException.ThrowIfNull(tree);
        return tree.WithAbove(id) is { Count: > 0 } units
            ? new StoredUnitPath(units.Reverse().Select(unit => KeyValuePair.Create(unit.UnitType, unit.Id)))
            : null;
    }

    /// <summary>The unit of this type on the path; <see langword="null"/> when the path has none.</summary>
    /// <param name="unitType">The unit type.</param>
    public UnitId? Find(Type unitType)
    {
        foreach (var (type, id) in _units)
        {
            if (type == unitType)
                return id;
        }

        return null;
    }

    /// <inheritdoc cref="Find(Type)"/>
    /// <typeparam name="TUnit">The unit type.</typeparam>
    public UnitId? Find<TUnit>()
        where TUnit : Unit => Find(typeof(TUnit));

    /// <summary>The path as text, for logs: <c>Workspace 0193…/Project 0193…</c>.</summary>
    public override string ToString() => string.Join('/', _units.Select(unit => $"{unit.Key.Name} {unit.Value}"));

    private sealed class StoredUnitPath(
        IEnumerable<KeyValuePair<Type, UnitId>> units
    ) : UnitPath(units);
}

/// <summary>A path that ends at a <typeparamref name="TUnit"/>.</summary>
/// <typeparam name="TUnit">The unit type of the last unit.</typeparam>
public sealed class UnitPath<TUnit> : UnitPath
    where TUnit : Unit
{
    internal UnitPath(IEnumerable<KeyValuePair<Type, UnitId>> units)
        : base(units)
    {
    }

    /// <summary>Adds the unit one level lower.</summary>
    /// <typeparam name="TChild">A unit type directly below <typeparamref name="TUnit"/>.</typeparam>
    /// <param name="id">The unit.</param>
    public UnitPath<TChild> Then<TChild>(UnitId id)
        where TChild : Unit<TUnit> => new([.. Units, new(typeof(TChild), id)]);
}
