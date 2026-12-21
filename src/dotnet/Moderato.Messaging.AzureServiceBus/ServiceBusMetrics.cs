using System.Diagnostics.Metrics;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>
/// The adapter's instrument, on the <see cref="MessagingTelemetry.MeterName"/> meter with the same tags as the pump's.
/// </summary>
internal sealed class ServiceBusMetrics : IDisposable
{
    /// <summary>Counter: received messages settled on the broker, by outcome.</summary>
    public const string SettlementsInstrument = "moderato.messaging.servicebus.settlements";

    public const string Completed = "completed";
    public const string DeadLettered = "dead_lettered";
    public const string Abandoned = "abandoned";

    private readonly Meter _meter;
    private readonly bool _isOwnMeter;
    private readonly Counter<long> _settlements;

    public ServiceBusMetrics(IMeterFactory? meterFactory)
    {
        _isOwnMeter = meterFactory is null;
        _meter = meterFactory?.Create(MessagingTelemetry.MeterName) ?? new Meter(MessagingTelemetry.MeterName);
        _settlements = _meter.CreateCounter<long>(
            SettlementsInstrument,
            "{message}",
            "Received Service Bus messages settled: completed, dead_lettered or abandoned (redelivered).");
    }

    public void Settled(ServiceBusSubscriptionDefinition subscription, string outcome) =>
        _settlements.Add(
            1,
            new(MessagingTelemetry.ModuleTag, subscription.Module),
            new(MessagingTelemetry.SubscriptionTag, subscription.Subscription),
            new(MessagingTelemetry.OutcomeTag, outcome));

    public void Dispose()
    {
        if (_isOwnMeter)
        {
            _meter.Dispose();
        }
    }
}
