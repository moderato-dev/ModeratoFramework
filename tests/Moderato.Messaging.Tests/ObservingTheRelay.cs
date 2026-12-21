using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Moderato.Messaging.InProcess;
using Moderato.Messaging.Tests.Fixtures;

namespace Moderato.Messaging.Tests;

public sealed class ObservingTheRelay : IDisposable
{
    // Meters and listeners are process-wide: a module name of its own keeps parallel tests apart.
    private const string Module = "observedOrders";

    private readonly FakeTimeProvider _time = new(MessagingTestHost.Start);
    private readonly RecordingTransport _transport = new();
    private readonly RecordingLoggerProvider _logs = new();
    private readonly MetricRecorder _metrics = new();
    private readonly ServiceProvider _provider;
    private readonly InMemoryOutboxStore _store;

    public ObservingTheRelay()
    {
        var services = MessagingTestHost.Services(_time, new HandlerScript());
        services.AddLogging(logging => logging.AddProvider(_logs));
        services.AddMessaging(Module, m => m.Publishes<ObservedOrderPaidIntegrationEvent>().UseInMemoryStores());
        services.AddModeratoMessaging(m => m.UseTransport(_ => _transport).ConfigureRelay(o =>
        {
            o.MaxAttempts = 2;
            o.RetryJitterRatio = 0;
        }));
        _provider = services.Build();
        _store = _provider.OutboxStore(Module);
    }

    public void Dispose()
    {
        _provider.Dispose();
        _metrics.Dispose();
        _logs.Dispose();
    }

    private OutboxRelay Relay => _provider.GetRequiredService<OutboxRelay>();

    private MessageEnvelope Append()
    {
        var envelope = new MessageEnvelope
        {
            MessageId = Guid.CreateVersion7(_time.GetUtcNow()),
            Type = ObservedOrderPaidIntegrationEvent.MessageType,
            Source = Module,
            OccurredAt = _time.GetUtcNow(),
            Body = Encoding.UTF8.GetBytes("{}"),
        };
        _store.Append(envelope);
        return envelope;
    }

    [Fact]
    public async Task Counts_published_messages_per_module()
    {
        Append();
        Append();

        await Relay.RelayOnceAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, _metrics.Sum(MessagingTelemetry.PublishedInstrument, Module));
    }

    [Fact]
    public async Task Counts_failed_and_dead_lettered_messages()
    {
        Append();
        _transport.ThenThrow().ThenThrow();

        await Relay.RelayOnceAsync(TestContext.Current.CancellationToken);
        _time.Advance(TimeSpan.FromHours(1));
        await Relay.RelayOnceAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, _metrics.Sum(MessagingTelemetry.FailedInstrument, Module));
        Assert.Equal(1, _metrics.Sum(MessagingTelemetry.DeadLetteredInstrument, Module));
    }

    [Fact]
    public async Task Reports_the_backlog_and_the_age_of_the_oldest_pending_message()
    {
        Append();
        _time.Advance(TimeSpan.FromSeconds(30));
        Append();
        _transport.ThenThrow();
        await Relay.RelayOnceAsync(TestContext.Current.CancellationToken);
        _time.Advance(TimeSpan.FromSeconds(15));

        Assert.Equal(2, _metrics.Last(MessagingTelemetry.BacklogInstrument, Module));
        Assert.Equal(45, _metrics.Last(MessagingTelemetry.OldestAgeInstrument, Module));
        Assert.Equal(0, _metrics.Last(MessagingTelemetry.DeadLettersInstrument, Module));
    }

    [Fact]
    public async Task Logs_a_failed_send_as_a_warning_with_the_message_id()
    {
        var message = Append();
        _transport.ThenThrow("Broker unreachable.");

        await Relay.RelayOnceAsync(TestContext.Current.CancellationToken);

        var entry = Assert.Single(
            _logs.Entries,
            e => e.Level == LogLevel.Warning && Equals(e.Values.GetValueOrDefault("MessageId"), message.MessageId));
        Assert.Equal(Module, entry.Values["Module"]);
        Assert.Contains("{MessageId}", (string)entry.Values["{OriginalFormat}"]!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Logs_a_dead_letter_as_an_error_with_the_reason()
    {
        var message = Append();
        _transport.ThenFail(_ => [new SendFailure(message.MessageId, "shipping: orders.not-found", IsPermanent: true)]);

        await Relay.RelayOnceAsync(TestContext.Current.CancellationToken);

        var entry = Assert.Single(
            _logs.Entries,
            e => e.Level == LogLevel.Error && Equals(e.Values.GetValueOrDefault("MessageId"), message.MessageId));
        Assert.Equal("shipping: orders.not-found", entry.Values["Error"]);
        Assert.Equal(ObservedOrderPaidIntegrationEvent.MessageType, entry.Values["MessageType"]);
    }
}
