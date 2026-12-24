using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Units;

/// <summary>The settable <see cref="IUnitContext"/> of a DI scope (scoped); unset = in no unit.</summary>
public sealed class UnitContextAccessor : IUnitContext
{
    private UnitPath? _path;
    private Func<UnitPath>? _lookUp;

    /// <inheritdoc/>
    public UnitPath? Path
    {
        get
        {
            if (_path is null && _lookUp is { } lookUp)
                _path = lookUp();

            return _path;
        }
    }

    internal UnitId? UnitId { get; private set; }

    /// <summary>Puts this scope in a unit. Setting the same path again is allowed; another one is an error.</summary>
    /// <param name="path">The unit with every unit above it.</param>
    /// <exception cref="InvalidOperationException">The scope already belongs to another unit.</exception>
    public void Set(UnitPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (Path is { } current && !current.Units.SequenceEqual(path.Units))
        {
            throw new InvalidOperationException(
                $"This scope already belongs to unit '{current}'; a scope belongs to one unit. Create a scope per "
                + "unit.");
        }

        _path = path;
        UnitId = path.Units[^1].Value;
    }

    // Only when something asks: the units above it are read from the database, in the tenant of the scope.
    internal void Restore(UnitId unitId, IUnitTree? tree)
    {
        UnitId = unitId;
        _lookUp = () => tree is null
            ? throw new InvalidOperationException(
                $"This work is in unit '{unitId}', but this app does not say where its units are stored: "
                + "services.AddUnitTree<TDbContext>().")
            : UnitPath.Find(tree.GetNow(), unitId) ?? throw new InvalidOperationException(
                $"This work is in unit '{unitId}', which does not exist (any more) in its tenant.");
    }
}
