using System.Diagnostics;
using System.Diagnostics.Metrics;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moderato.Messaging.AzureServiceBus.Tests.Fixtures;

namespace Moderato.Messaging.AzureServiceBus.Tests;

public sealed class SettlingDeliveries : IDisposable
{
    private static readonly ServiceBusSubscriptionDefinition Subscription = new(
        "payments",
        "orders.payments.payment-succeeded.v1",
        "orders.payments.payment-succeeded.v1",
        "orders",
        "payments.payment-succeeded.v1");

    private static readonly ConsumerRetry Retry = new(
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(10),
        MaxDeliveryCount: 10);

    private readonly FakeTimeProvider _time = new();
    private readonly RecordingSettlement _settlement = new();
    private readonly ServiceBusMetrics _metrics = new(meterFactory: null);

    public void Dispose() => _metrics.Dispose();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Passes_the_subscription_the_envelope_and_the_delivery_count_to_the_pump()
    {
        var pump = new ScriptedPump(() => DeliveryResult.Handled);

        await Consumer(pump).ConsumeAsync(Message(deliveryCount: 3), _settlement, Token, Token);

        var call = Assert.Single(pump.Calls);
        Assert.Equal(
            ("orders.payments.payment-succeeded.v1", "payments.payment-succeeded.v1", 3),
            (call.Subscription, call.Envelope.Type, call.DeliveryCount));
    }

    [Fact]
    public async Task Completes_a_handled_message()
    {
        await Consumer(new ScriptedPump(() => DeliveryResult.Handled)).ConsumeAsync(
            Message(),
            _settlement,
            Token,
            Token);

        Assert.Equal(["complete"], _settlement.Actions);
    }

    [Fact]
    public async Task Completes_a_duplicate()
    {
        await Consumer(new ScriptedPump(() => DeliveryResult.Duplicate)).ConsumeAsync(
            Message(),
            _settlement,
            Token,
            Token);

        Assert.Equal(["complete"], _settlement.Actions);
    }

    [Fact]
    public async Task Dead_letters_a_rejected_message_at_once_with_the_reason()
    {
        await Consumer(
            new ScriptedPump(() => DeliveryResult.Rejected("orders.not-found: Order 7 does not exist."))).ConsumeAsync(
                Message(),
                _settlement,
                Token,
                Token);

        Assert.Equal(["dead-letter Rejected: orders.not-found: Order 7 does not exist."], _settlement.Actions);
    }

    [Fact]
    public async Task Dead_letters_a_message_without_handler()
    {
        await Consumer(new ScriptedPump(() => DeliveryResult.NoHandler)).ConsumeAsync(
            Message(),
            _settlement,
            Token,
            Token);

        Assert.Equal([$"dead-letter NoHandler: {DeliveryResult.NoHandler.Reason}"], _settlement.Actions);
    }

    [Fact]
    public async Task Dead_letters_a_message_that_is_not_an_envelope_without_calling_the_pump()
    {
        var pump = new ScriptedPump(() => DeliveryResult.Handled);
        var foreign = ServiceBusModelFactory.ServiceBusReceivedMessage(
            body: BinaryData.FromString("{}"),
            messageId: "foreign-1",
            subject: "x",
            deliveryCount: 1);

        await Consumer(pump).ConsumeAsync(foreign, _settlement, Token, Token);

        Assert.Empty(pump.Calls);
        Assert.StartsWith(
            "dead-letter InvalidEnvelope: MessageId",
            Assert.Single(_settlement.Actions),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Abandons_a_failed_message_after_a_backoff_and_the_broker_dead_letters_it_at_max_delivery_count()
    {
        var consumed = Consumer(
            new ScriptedPump(() => throw new InvalidOperationException("Database unreachable."))).ConsumeAsync(
                Message(deliveryCount: 2),
                _settlement,
                Token,
                Token);

        _time.Advance(TimeSpan.FromSeconds(2) - TimeSpan.FromTicks(1));
        Assert.Empty(_settlement.Actions);
        _time.Advance(TimeSpan.FromTicks(1));
        await consumed;

        Assert.Equal(["abandon"], _settlement.Actions);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(4, 8)]
    [InlineData(5, 10)]
    [InlineData(9, 10)]
    [InlineData(10, 0)]
    public void Doubles_the_backoff_per_delivery_up_to_the_maximum_and_skips_it_on_the_last_delivery(
        int deliveryCount,
        int seconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(seconds), Retry.DelayBeforeAbandon(deliveryCount));
    }

    [Fact]
    public async Task Abandons_at_once_when_the_processor_stops_during_the_backoff()
    {
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var consumed = Consumer(
            new ScriptedPump(() => throw new InvalidOperationException("Database unreachable."))).ConsumeAsync(
                Message(),
                _settlement,
                stopping.Token,
                Token);

        await stopping.CancelAsync();
        await consumed;

        Assert.Equal(["abandon"], _settlement.Actions);
    }

    [Fact]
    public async Task Runs_the_handler_outside_the_brokers_activity_so_the_trace_continues_from_the_envelope()
    {
        var pump = new ScriptedPump(() => DeliveryResult.Handled);
        using var listener = ListenTo("Azure.Messaging.ServiceBus");
        using var source = new ActivitySource("Azure.Messaging.ServiceBus");
        using var processActivity = source.StartActivity("ServiceBusSessionProcessor.ProcessSessionMessage");
        Assert.NotNull(processActivity);

        await Consumer(pump).ConsumeAsync(Message(), _settlement, Token, Token);

        Assert.Null(Assert.Single(pump.Calls).Ambient);
        Assert.Same(processActivity, Activity.Current);
    }

    [Fact]
    public async Task Releases_the_session_of_a_message_without_partition_key_so_the_next_session_starts_at_once()
    {
        await Consumer(new ScriptedPump(() => DeliveryResult.Handled)).ConsumeAsync(
            Message(partitionKey: null),
            _settlement,
            Token,
            Token);

        Assert.Equal(["complete", "release"], _settlement.Actions);
    }

    [Fact]
    public async Task Counts_each_settlement_by_subscription_and_outcome()
    {
        var measurements = new List<(long Value, string? Outcome, string? Subscription)>();
        using var meterListener = new MeterListener();
        meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == MessagingTelemetry.MeterName
                && instrument.Name == ServiceBusMetrics.SettlementsInstrument)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        meterListener.SetMeasurementEventCallback<long>((_, value, tags, _) => measurements.Add((
            value,
            Tag(tags, MessagingTelemetry.OutcomeTag),
            Tag(tags, MessagingTelemetry.SubscriptionTag))));
        meterListener.Start();
        using var metrics = new ServiceBusMetrics(meterFactory: null);

        await Consumer(new ScriptedPump(() => DeliveryResult.Rejected("no")), metrics).ConsumeAsync(
            Message(),
            _settlement,
            Token,
            Token);

        Assert.Contains((1L, "dead_lettered", Subscription.Subscription), measurements);
    }

    private SubscriptionConsumer Consumer(IMessagePump pump, ServiceBusMetrics? metrics = null) =>
        new(Subscription, pump, Retry, _time, metrics ?? _metrics, NullLogger.Instance);

    private static ServiceBusReceivedMessage Message(int deliveryCount = 1, string? partitionKey = "order-7")
    {
        var sent = ServiceBusEnvelopes.ToMessage(new MessageEnvelope
        {
            MessageId = Guid.CreateVersion7(),
            Type = "payments.payment-succeeded.v1",
            Source = "payments",
            OccurredAt = DateTimeOffset.UnixEpoch,
            Body = """{"orderId":7}"""u8.ToArray(),
            PartitionKey = partitionKey,
        });
        return ServiceBusModelFactory.ServiceBusReceivedMessage(
            body: sent.Body,
            messageId: sent.MessageId,
            sessionId: sent.SessionId,
            subject: sent.Subject,
            properties: sent.ApplicationProperties,
            deliveryCount: deliveryCount);
    }

    private static ActivityListener ListenTo(string sourceName)
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == sourceName,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    private static string? Tag(ReadOnlySpan<KeyValuePair<string, object?>> tags, string name)
    {
        foreach (var tag in tags)
        {
            if (tag.Key == name)
            {
                return tag.Value as string;
            }
        }

        return null;
    }
}
