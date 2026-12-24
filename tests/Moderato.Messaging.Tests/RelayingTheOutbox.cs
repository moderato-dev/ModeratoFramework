using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Context;
using Moderato.Messaging.InProcess;
using Moderato.Messaging.Tests.Fixtures;

namespace Moderato.Messaging.Tests;

public sealed class RelayingTheOutbox : IDisposable
{
    private readonly FakeTimeProvider _time = new(MessagingTestHost.Start);
    private readonly HandlerScript _script = new();
    private readonly InMemoryOutboxStore _store;
    private readonly RecordingTransport _transport = new();
    private readonly List<ServiceProvider> _providers = [];

    public RelayingTheOutbox() => _store = new InMemoryOutboxStore(_time);

    public void Dispose() => _providers.ForEach(provider => provider.Dispose());

    private OutboxRelay Relay(
        Action<OutboxRelayOptions>? configure = null,
        RecordingTransport? transport = null,
        IOutboxStore? store = null,
        IContextGate? gate = null)
    {
        var services = MessagingTestHost.Services(_time, _script);
        if (gate is not null)
            services.AddSingleton(gate);
        services.AddMessaging("orders", m =>
        {
            m.Publishes<OrderPaidIntegrationEvent>();
            m.Services.AddKeyedSingleton("orders", store ?? _store);
        });
        services.AddModeratoMessaging(m => m
            .UseTransport(_ => transport ?? _transport)
            .ConfigureRelay(options =>
            {
                options.RetryJitterRatio = 0;
                configure?.Invoke(options);
            }));
        var provider = services.Build();
        _providers.Add(provider);
        return provider.GetRequiredService<OutboxRelay>();
    }

    private MessageEnvelope Append(int orderId = 7)
    {
        var envelope = new MessageEnvelope
        {
            MessageId = Guid.CreateVersion7(_time.GetUtcNow()),
            Type = MessagingTestHost.OrderPaidType,
            Source = "orders",
            OccurredAt = _time.GetUtcNow(),
            Body = System.Text.Encoding.UTF8.GetBytes($$"""{"orderId":{{orderId}},"amount":1}"""),
        };
        _store.Append(envelope);
        return envelope;
    }

    private InMemoryOutboxEntry Entry(MessageEnvelope envelope) =>
        _store.Entries.Single(entry => entry.Envelope.MessageId == envelope.MessageId);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sends_committed_messages_and_marks_them_sent()
    {
        var relay = Relay();
        var message = Append();

        var relayed = await relay.RelayOnceAsync(Token);

        Assert.Equal(1, relayed);
        Assert.Equal(message.MessageId, Assert.Single(_transport.Sent).MessageId);
        Assert.Equal(OutboxEntryState.Sent, Entry(message).State);
    }

    [Fact]
    public async Task Sends_nothing_when_the_outbox_is_empty()
    {
        Assert.Equal(0, await Relay().RelayOnceAsync(Token));
        Assert.Empty(_transport.Batches);
    }

    [Fact]
    public async Task Sends_oldest_first_in_batches_of_the_configured_size()
    {
        var relay = Relay(options => options.BatchSize = 2);
        var messages = Enumerable.Range(1, 3).Select(i => Append(i)).ToList();

        await relay.RelayOnceAsync(Token);
        await relay.RelayOnceAsync(Token);

        Assert.Equal([2, 1], _transport.Batches.Select(batch => batch.Count));
        Assert.Equal(messages.Select(m => m.MessageId), _transport.Sent.Select(m => m.MessageId));
    }

    [Fact]
    public async Task Marks_nothing_sent_when_the_transport_throws_and_retries_after_the_backoff()
    {
        _transport.ThenThrow("Broker unreachable.");
        var relay = Relay(options => options.RetryBaseDelay = TimeSpan.FromSeconds(10));
        var message = Append();

        await relay.RelayOnceAsync(Token);

        var entry = Entry(message);
        Assert.Equal(OutboxEntryState.Pending, entry.State);
        Assert.Equal(1, entry.FailedAttempts);
        Assert.Contains("Broker unreachable.", entry.LastError, StringComparison.Ordinal);
        Assert.Equal(MessagingTestHost.Start.AddSeconds(10), entry.RetryAt);

        _time.Advance(TimeSpan.FromSeconds(9));
        Assert.Equal(0, await relay.RelayOnceAsync(Token));
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, await relay.RelayOnceAsync(Token));
        Assert.Equal(OutboxEntryState.Sent, Entry(message).State);
    }

    [Fact]
    public async Task Backs_off_exponentially_up_to_the_maximum_delay()
    {
        var relay = Relay(options =>
        {
            options.RetryBaseDelay = TimeSpan.FromSeconds(1);
            options.RetryBackoffFactor = 2;
            options.RetryMaxDelay = TimeSpan.FromSeconds(5);
        });
        var message = Append();
        var delays = new List<TimeSpan>();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            _transport.ThenThrow();
            await relay.RelayOnceAsync(Token);
            var retryAt = Entry(message).RetryAt!.Value;
            delays.Add(retryAt - _time.GetUtcNow());
            _time.Advance(retryAt - _time.GetUtcNow());
        }

        Assert.Equal([1, 2, 4, 5, 5], delays.Select(delay => delay.TotalSeconds));
    }

    [Fact]
    public async Task Shortens_the_delay_by_at_most_the_jitter_ratio()
    {
        var relay = Relay(options =>
        {
            options.RetryBaseDelay = TimeSpan.FromSeconds(10);
            options.RetryJitterRatio = 0.5;
        });
        var messages = Enumerable.Range(1, 20).Select(i => Append(i)).ToList();
        _transport.ThenThrow();

        await relay.RelayOnceAsync(Token);

        Assert.All(messages, message =>
            Assert.InRange(
                Entry(message).RetryAt!.Value - MessagingTestHost.Start,
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Marks_the_confirmed_messages_sent_and_retries_only_the_failed_ones()
    {
        var relay = Relay();
        var ok = Append(1);
        var failed = Append(2);
        _transport.ThenFail(_ => [new SendFailure(failed.MessageId, "shipping: handler failed")]);

        await relay.RelayOnceAsync(Token);

        Assert.Equal(OutboxEntryState.Sent, Entry(ok).State);
        Assert.Equal(OutboxEntryState.Pending, Entry(failed).State);
        Assert.Equal("shipping: handler failed", Entry(failed).LastError);
    }

    [Fact]
    public async Task Dead_letters_a_permanent_failure_at_once_with_its_error()
    {
        var relay = Relay();
        var message = Append();
        _transport.ThenFail(_ => [new SendFailure(message.MessageId, "shipping: orders.not-found", IsPermanent: true)]);

        await relay.RelayOnceAsync(Token);

        var entry = Entry(message);
        Assert.Equal(OutboxEntryState.DeadLettered, entry.State);
        Assert.Equal("shipping: orders.not-found", entry.LastError);
        Assert.Null(entry.RetryAt);
    }

    [Fact]
    public async Task Dead_letters_a_message_after_the_maximum_attempts_with_the_last_error()
    {
        var relay = Relay(options => options.MaxAttempts = 3);
        var message = Append();

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            _transport.ThenThrow($"Failure {attempt}.");
            await relay.RelayOnceAsync(Token);
            _time.Advance(TimeSpan.FromHours(1));
        }

        var entry = Entry(message);
        Assert.Equal(OutboxEntryState.DeadLettered, entry.State);
        Assert.Equal(3, entry.FailedAttempts);
        Assert.Contains("Failure 3.", entry.LastError, StringComparison.Ordinal);
        Assert.Equal(0, await relay.RelayOnceAsync(Token));
    }

    [Fact]
    public async Task Never_lets_a_second_relay_send_a_leased_message()
    {
        _transport.Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = Relay();
        var otherTransport = new RecordingTransport();
        var second = Relay(transport: otherTransport);
        Append();

        var inFlight = first.RelayOnceAsync(Token);
        await _transport.SendStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
        var relayedBySecond = await second.RelayOnceAsync(Token);
        _transport.Gate.SetResult();
        await inFlight;

        Assert.Equal(0, relayedBySecond);
        Assert.Empty(otherTransport.Sent);
        Assert.Single(_transport.Sent);
    }

    [Fact]
    public async Task Lets_another_relay_take_over_when_the_lease_expired()
    {
        _transport.Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var stuck = Relay(options => options.LeaseDuration = TimeSpan.FromSeconds(30));
        var otherTransport = new RecordingTransport();
        var second = Relay(options => options.LeaseDuration = TimeSpan.FromSeconds(30), otherTransport);
        var message = Append();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var inFlight = stuck.RelayOnceAsync(stop.Token);
        await _transport.SendStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
        _time.Advance(TimeSpan.FromSeconds(30));
        var taken = await second.RelayOnceAsync(Token);
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => inFlight);

        Assert.Equal(1, taken);
        Assert.Equal(message.MessageId, Assert.Single(otherTransport.Sent).MessageId);
        Assert.Equal(OutboxEntryState.Sent, Entry(message).State);
    }

    [Fact]
    public async Task Sends_a_message_again_when_marking_it_sent_failed_after_the_transport_confirmed()
    {
        var crashing = new CrashingOutboxStore(_store);
        var relay = Relay(options => options.LeaseDuration = TimeSpan.FromSeconds(30), store: crashing);
        var message = Append();

        await relay.RelayOnceAsync(Token);
        Assert.Equal(OutboxEntryState.Pending, Entry(message).State);
        _time.Advance(TimeSpan.FromSeconds(30));
        await relay.RelayOnceAsync(Token);

        Assert.Equal([message.MessageId, message.MessageId], _transport.Sent.Select(m => m.MessageId));
        Assert.Equal(OutboxEntryState.Sent, Entry(message).State);
    }

    [Fact]
    public async Task Does_not_mark_anything_when_the_send_is_cancelled()
    {
        _transport.Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var relay = Relay();
        var message = Append();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var inFlight = relay.RelayOnceAsync(stop.Token);
        await _transport.SendStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
        await stop.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => inFlight);
        var entry = Entry(message);
        Assert.Equal(OutboxEntryState.Pending, entry.State);
        Assert.Equal(0, entry.FailedAttempts);
    }

    /// <summary>Loses the "sent" update once, as if the process died right after the transport confirmed.</summary>
    private sealed class CrashingOutboxStore(
        IOutboxStore inner
    ) : IOutboxStore
    {
        private int _isCrashed;

        public void Append(MessageEnvelope envelope) => inner.Append(envelope);

        public Task<IReadOnlyList<OutboxMessage>> LeaseBatchAsync(
            int maxCount,
            TimeSpan leaseDuration,
            CancellationToken cancellationToken) =>
            inner.LeaseBatchAsync(maxCount, leaseDuration, cancellationToken);

        public Task MarkSentAsync(IReadOnlyCollection<Guid> messageIds, CancellationToken cancellationToken) =>
            Interlocked.Exchange(ref _isCrashed, 1) == 0
                ? throw new InvalidOperationException("Process died.")
                : inner.MarkSentAsync(messageIds, cancellationToken);

        public Task MarkFailedAsync(
            Guid messageId,
            string lastError,
            DateTimeOffset? retryAt,
            CancellationToken cancellationToken) =>
            inner.MarkFailedAsync(messageId, lastError, retryAt, cancellationToken);

        public Task PostponeAsync(
            IReadOnlyCollection<Guid> messageIds,
            DateTimeOffset until,
            CancellationToken cancellationToken) =>
            inner.PostponeAsync(messageIds, until, cancellationToken);

        public Task<OutboxBacklog> GetBacklogAsync(CancellationToken cancellationToken) =>
            inner.GetBacklogAsync(cancellationToken);
    }

    [Fact]
    public async Task Keeps_the_messages_behind_a_closed_gate_and_sends_them_once_it_opens()
    {
        var gate = new Gate();
        var relay = Relay(gate: gate);
        var message = Append();

        await relay.RelayOnceAsync(Token);
        Assert.Equal((OutboxEntryState.Pending, 0), (Entry(message).State, Entry(message).FailedAttempts));

        gate.IsOpen = true;
        _time.Advance(ContextGates.RecheckDelay);
        await relay.RelayOnceAsync(Token);
        Assert.Equal(OutboxEntryState.Sent, Entry(message).State);
    }

    private sealed class Gate : IContextGate
    {
        public bool IsOpen { get; set; }

        public ValueTask<bool> IsOpenAsync(
            IReadOnlyDictionary<string, string> headers,
            CancellationToken cancellationToken) => ValueTask.FromResult(IsOpen);
    }
}
