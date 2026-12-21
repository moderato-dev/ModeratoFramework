using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace Moderato.Messaging;

/// <summary>The relay and pump instruments; the gauges read the backlog the relay last fetched per module.</summary>
internal sealed class MessagingMetrics : IDisposable
{
    private readonly Meter _meter;
    private readonly bool _isOwnMeter;
    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<string, OutboxBacklog> _backlogs = new(StringComparer.Ordinal);
    private readonly Counter<long> _published;
    private readonly Counter<long> _failed;
    private readonly Counter<long> _deadLettered;
    private readonly Counter<long> _deliveries;
    private readonly Counter<long> _handlerRetries;

    public MessagingMetrics(IMeterFactory? meterFactory, TimeProvider time)
    {
        _time = time;
        _isOwnMeter = meterFactory is null;
        _meter = meterFactory?.Create(MessagingTelemetry.MeterName) ?? new Meter(MessagingTelemetry.MeterName);
        _published = _meter.CreateCounter<long>(
            MessagingTelemetry.PublishedInstrument,
            "{message}",
            "Outbox messages the transport confirmed.");
        _failed = _meter.CreateCounter<long>(
            MessagingTelemetry.FailedInstrument,
            "{message}",
            "Failed send attempts that will be retried.");
        _deadLettered = _meter.CreateCounter<long>(
            MessagingTelemetry.DeadLetteredInstrument,
            "{message}",
            "Outbox messages dead-lettered.");
        _deliveries = _meter.CreateCounter<long>(
            MessagingTelemetry.DeliveriesInstrument,
            "{delivery}",
            "Deliveries to a subscription, by outcome.");
        _handlerRetries = _meter.CreateCounter<long>(
            MessagingTelemetry.HandlerRetriesInstrument,
            "{run}",
            "Handler runs repeated after MessageOutcome.Retry.");
        _meter.CreateObservableGauge(
            MessagingTelemetry.BacklogInstrument,
            () => Observe(backlog => backlog.PendingCount),
            "{message}",
            "Pending outbox messages.");
        _meter.CreateObservableGauge(
            MessagingTelemetry.DeadLettersInstrument,
            () => Observe(backlog => backlog.DeadLetteredCount),
            "{message}",
            "Dead-lettered outbox messages.");
        _meter.CreateObservableGauge(
            MessagingTelemetry.OldestAgeInstrument,
            ObserveOldestAge,
            "s",
            "Age of the oldest pending outbox message.");
    }

    public void Published(string module, int count) => _published.Add(count, Module(module));

    public void Failed(string module) => _failed.Add(1, Module(module));

    public void DeadLettered(string module) => _deadLettered.Add(1, Module(module));

    public void Backlog(string module, OutboxBacklog backlog) => _backlogs[module] = backlog;

    public void Delivered(MessageSubscription subscription, string outcome) =>
        _deliveries.Add(
            1,
            new(MessagingTelemetry.ModuleTag, subscription.Module),
            new(MessagingTelemetry.SubscriptionTag, subscription.Name),
            new(MessagingTelemetry.OutcomeTag, outcome));

    public void HandlerRetried(MessageSubscription subscription) =>
        _handlerRetries.Add(
            1,
            new(MessagingTelemetry.ModuleTag, subscription.Module),
            new(MessagingTelemetry.SubscriptionTag, subscription.Name));

    public void Dispose()
    {
        if (_isOwnMeter)
        {
            _meter.Dispose();
        }
    }

    private static KeyValuePair<string, object?> Module(string module) => new(MessagingTelemetry.ModuleTag, module);

    private IEnumerable<Measurement<int>> Observe(Func<OutboxBacklog, int> value) =>
        _backlogs.Select(pair => new Measurement<int>(value(pair.Value), Module(pair.Key)));

    private IEnumerable<Measurement<double>> ObserveOldestAge()
    {
        var now = _time.GetUtcNow();
        return _backlogs.Select(pair => new Measurement<double>(
            pair.Value.OldestPendingAt is { } oldest ? Math.Max(0, (now - oldest).TotalSeconds) : 0,
            Module(pair.Key)));
    }
}
