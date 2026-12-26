namespace Moderato.Units.EntityFrameworkCore;

/// <summary>A DbContext with unit-owned rows. The unit query filter reads <see cref="UnitIsolation"/> of the DbContext
/// that runs the query: <c>public UnitIsolation UnitIsolation { get; } = new(unitContext);</c></summary>
public interface IUnitIsolatedDbContext
{
    /// <summary>The unit of this DbContext's scope.</summary>
    UnitIsolation UnitIsolation { get; }
}
