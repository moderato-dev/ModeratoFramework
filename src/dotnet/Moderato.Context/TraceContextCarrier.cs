using System.Diagnostics;

namespace Moderato.Context;

/// <summary>Carries the W3C trace context of <see cref="Activity.Current"/>; never baggage.</summary>
internal sealed class TraceContextCarrier : IContextCarrier
{
    private static readonly ActivitySource Source = new(ContextTelemetry.ActivitySourceName);

    public void Capture(IDictionary<string, string> headers)
    {
        var activity = Activity.Current;
        if (activity is null || activity.IdFormat != ActivityIdFormat.W3C || activity.Id is null)
        {
            return;
        }

        headers[ContextHeaders.TraceParent] = activity.Id;
        if (activity.TraceStateString is { } traceState)
        {
            headers[ContextHeaders.TraceState] = traceState;
        }
    }

    public IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope)
    {
        headers.TryGetValue(ContextHeaders.TraceState, out var traceState);
        if (!headers.TryGetValue(ContextHeaders.TraceParent, out var traceParent)
            || !ActivityContext.TryParse(traceParent, traceState, isRemote: true, out var parent))
        {
            return NoRestore.Instance;
        }

        // Null when no listener samples the source: nothing is recorded, so there is nothing to link either.
        return (IDisposable?)Source.StartActivity(ContextTelemetry.RestoreActivityName, ActivityKind.Consumer, parent)
            ?? NoRestore.Instance;
    }
}
