using Moderato.Units;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units;

/// <summary>The unit isolation state of one DbContext, read by the unit query filter and the save guard. No way
/// around it: a list over several units is <c>AcrossUnits</c>, other work runs in a scope per unit.</summary>
public sealed class UnitIsolation
{
    private readonly IUnitContext _unitContext;

    /// <summary>Creates the state for a DbContext of the scope of <paramref name="unitContext"/>.</summary>
    /// <param name="unitContext">The scope's unit context.</param>
    public UnitIsolation(IUnitContext unitContext)
    {
        ArgumentNullException.ThrowIfNull(unitContext);
        _unitContext = unitContext;
    }

    internal UnitPath? Path => _unitContext.Path;

    // No unit where one is needed is a bug: it throws instead of returning nothing, or everything.
    internal UnitId Required(Type unitType) =>
        _unitContext.Path?.Find(unitType) ?? throw new InvalidOperationException(
            $"Rows of a {unitType.Name} are used in a scope without one (the scope is in "
            + $"{_unitContext.Path?.ToString() ?? "no unit"}). Set the unit at the edge: "
            + "UnitContextAccessor.Set(UnitPath).");
}
