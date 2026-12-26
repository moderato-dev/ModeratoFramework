using System.Diagnostics;

namespace Moderato.Http;

// HttpClient's diagnostics handler sits below every DelegatingHandler and writes baggage too, which third parties must
// not get.
internal sealed class TraceOnlyPropagator : DistributedContextPropagator
{
    private const string Baggage = "baggage";
    private static readonly DistributedContextPropagator Default = CreateDefaultPropagator();

    public override IReadOnlyCollection<string> Fields { get; } =
        [.. Default.Fields.Where(field => !string.Equals(field, Baggage, StringComparison.OrdinalIgnoreCase))];

    public override void Inject(Activity? activity, object? carrier, PropagatorSetterCallback? setter)
    {
        if (setter is null)
            return;

        Default.Inject(activity, carrier, (target, name, value) =>
        {
            if (!string.Equals(name, Baggage, StringComparison.OrdinalIgnoreCase))
                setter(target, name, value);
        });
    }

    public override void ExtractTraceIdAndState(
        object? carrier,
        PropagatorGetterCallback? getter,
        out string? traceId,
        out string? traceState) =>
        Default.ExtractTraceIdAndState(carrier, getter, out traceId, out traceState);

    public override IEnumerable<KeyValuePair<string, string?>>? ExtractBaggage(
        object? carrier,
        PropagatorGetterCallback? getter) =>
        Default.ExtractBaggage(carrier, getter);
}
