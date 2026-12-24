namespace Moderato.Units.Abstractions;

/// <summary>The stored units of the current tenant (or app), kept in memory. An app registers it where the units are
/// stored: <c>services.AddUnitTree&lt;TDbContext&gt;()</c>.</summary>
public interface IUnitTree
{
    /// <summary>The units; none in the host scope of an app with tenants. A change by another instance is seen within a
    /// second.</summary>
    ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken);

    /// <inheritdoc cref="GetAsync"/>
    /// <remarks>For code that cannot wait, such as a synchronous save.</remarks>
    UnitTree GetNow();

    /// <summary>Forgets what is in memory: after a change of units that did not go through <c>SaveChanges</c>
    /// (<c>ExecuteUpdate</c>, SQL).</summary>
    void Evict();
}
