using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Units;

// Only the ID of the own unit travels (ADR-0065): a unit that moved since works with its new parent.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class UnitContextCarrier(
    UnitContextAccessor unit
) : IContextCarrier
{
    public void Capture(IDictionary<string, string> headers)
    {
        if (unit.UnitId is { } unitId)
            headers[ContextHeaders.UnitId] = unitId.ToString();
    }

    public IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope)
    {
        if (headers.TryGetValue(ContextHeaders.UnitId, out var value))
        {
            scope.GetRequiredService<UnitContextAccessor>().Restore(
                UnitId.Parse(value, null),
                scope.GetService<IUnitTree>());
        }

        return NoUndo.Instance;
    }

    // The unit ends with its DI scope: nothing to undo.
    private sealed class NoUndo : IDisposable
    {
        public static readonly NoUndo Instance = new();

        public void Dispose()
        {
        }
    }
}
