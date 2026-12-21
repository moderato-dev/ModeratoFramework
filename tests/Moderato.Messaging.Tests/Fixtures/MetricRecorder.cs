using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace Moderato.Messaging.Tests.Fixtures;

/// <summary>
/// Records the measurements of the messaging meter. Listeners are global: filter on your own module tag.
/// </summary>
public sealed class MetricRecorder : IDisposable
{
    private readonly ConcurrentQueue<(string Instrument, double Value, IReadOnlyDictionary<string, object?> Tags)>
        _measurements = new();
    private readonly MeterListener _listener = new();

    public MetricRecorder()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == MessagingTelemetry.MeterName)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.SetMeasurementEventCallback<int>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.Start();
    }

    /// <summary>
    /// The sum of a counter, or the last value of a gauge, for measurements tagged with <paramref name="module"/>.
    /// </summary>
    public double Sum(string instrument, string module) =>
        _measurements.Where(
            m => m.Instrument == instrument && Equals(
                m.Tags.GetValueOrDefault(MessagingTelemetry.ModuleTag),
                module)).Sum(m => m.Value);

    public double? Last(string instrument, string module)
    {
        RecordObservables();
        return _measurements.LastOrDefault(
            m => m.Instrument == instrument && Equals(
                m.Tags.GetValueOrDefault(MessagingTelemetry.ModuleTag),
                module)) is { Instrument: not null } last
            ? last.Value
            : null;
    }

    public void RecordObservables() => _listener.RecordObservableInstruments();

    public void Dispose() => _listener.Dispose();

    private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var copy = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var tag in tags)
        {
            copy[tag.Key] = tag.Value;
        }

        _measurements.Enqueue((instrument.Name, value, copy));
    }
}
