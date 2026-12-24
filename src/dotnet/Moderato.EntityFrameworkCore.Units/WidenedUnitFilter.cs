using System.Collections;
using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Moderato.EntityFrameworkCore.Units;

// The only filter names IgnoreUnitFilterGuard lets through: AcrossUnits makes them, always with the filter on what the
// user may see. One instance per entity type: EF Core compares the constants of a cached query.
internal sealed class WidenedUnitFilter : IReadOnlyCollection<string>
{
    private static readonly ConcurrentDictionary<string, WidenedUnitFilter> Known = new(StringComparer.Ordinal);

    private WidenedUnitFilter(string entityName) => EntityName = entityName;

    public string EntityName { get; }

    public int Count => 1;

    public static WidenedUnitFilter Of(IReadOnlyEntityType entityType) =>
        Known.GetOrAdd(entityType.Name, static name => new WidenedUnitFilter(name));

    public IEnumerator<string> GetEnumerator()
    {
        yield return UnitOwnership.FilterNameOf(EntityName);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
