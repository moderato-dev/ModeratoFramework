namespace Moderato.Context;

/// <summary>Runs the registered carriers in registration order.</summary>
internal sealed class ContextPropagator(
    IEnumerable<IContextCarrier> carriers
) : IContextPropagator
{
    private readonly IContextCarrier[] _carriers = [.. carriers];

    public IReadOnlyDictionary<string, string> Capture()
    {
        var headers = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var carrier in _carriers)
        {
            carrier.Capture(headers);
        }

        return headers;
    }

    public IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope)
    {
        ArgumentNullException.ThrowIfNull(headers);
        ArgumentNullException.ThrowIfNull(scope);

        var restored = new Stack<IDisposable>(_carriers.Length);
        try
        {
            foreach (var carrier in _carriers)
            {
                restored.Push(carrier.Restore(headers, scope));
            }
        }
        catch
        {
            UndoAll(restored);
            throw;
        }

        return new Restored(restored);
    }

    private static void UndoAll(Stack<IDisposable> restored)
    {
        while (restored.TryPop(out var undo))
        {
            undo.Dispose();
        }
    }

    private sealed class Restored(
        Stack<IDisposable> restored
    ) : IDisposable
    {
        public void Dispose() => UndoAll(restored);
    }
}
