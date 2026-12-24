using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moderato.Context;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.Contract;
using Moderato.Results;

namespace Moderato.Messaging.InProcess.Tests;

public sealed class FlowingFromAggregateToSubscribers : IAsyncDisposable
{
    private static readonly TimeSpan Bounded = TimeSpan.FromSeconds(10);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
    private readonly List<IHost> _hosts = [];
    private InMemoryOutboxStore? _outbox;

    public async ValueTask DisposeAsync()
    {
        foreach (var host in _hosts)
        {
            await host.StopAsync(CancellationToken.None);
            host.Dispose();
        }
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private sealed record OrderNotFoundError(long OrderId) : DomainError("orders.not-found");

    private async Task<IServiceProvider> StartAsync(
        bool isRelayInBackground = false,
        bool isCrashingOnFirstMarkSent = false)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddSingleton<TimeProvider>(_time);
        builder.Services.AddSingleton(new ContractProbe());
        builder.Services.AddScoped<OrderRepository>();
        builder.Services.AddMessaging("orders", m =>
        {
            m.Publishes<OrderPaidIntegrationEvent>().Handles<OrderPaid, PublishOrderPaid>();
            m.Services.AddKeyedSingleton<IOutboxStore>("orders", (provider, _) =>
            {
                _outbox = new InMemoryOutboxStore(_time, provider.GetRequiredService<IOutboxSignal>());
                return isCrashingOnFirstMarkSent ? new CrashingOutboxStore(_outbox) : _outbox;
            });
        });
        builder.Services.AddMessaging(
            "shipping",
            m => m.On<OrderPaidIntegrationEvent>().HandleWith<ShipOrder>().UseInMemoryStores());
        builder.Services.AddMessaging(
            "invoicing",
            m => m.On<OrderPaidIntegrationEvent>().HandleWith<InvoiceOrder>().UseInMemoryStores());
        builder.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(options =>
        {
            options.IsEnabled = isRelayInBackground;
            options.PollingInterval = TimeSpan.FromHours(1);
            options.LeaseDuration = TimeSpan.FromSeconds(30);
            options.RetryBaseDelay = TimeSpan.FromSeconds(10);
            options.RetryJitterRatio = 0;
        }));
        var host = builder.Build();
        _hosts.Add(host);
        await host.StartAsync(Token);
        return host.Services;
    }

    private static async Task PayAsync(
        IServiceProvider services,
        long orderId,
        decimal amount,
        string userId = "user-42")
    {
        await using var request = services.CreateAsyncScope();
        request.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(userId);
        var order = new Order(orderId);
        order.Pay(amount);
        await request.ServiceProvider.GetRequiredService<OrderRepository>().SaveAsync(order, Token);
    }

    private static Task<int> RelayAsync(IServiceProvider services) =>
        services.GetRequiredService<OutboxRelay>().RelayOnceAsync(Token);

    private static ContractProbe Probe(IServiceProvider services) => services.GetRequiredService<ContractProbe>();

    private InMemoryOutboxEntry Entry => Assert.Single(_outbox!.Entries);

    [Fact]
    public async Task Delivers_an_event_raised_by_an_aggregate_to_every_subscriber_with_the_publishers_user()
    {
        var services = await StartAsync();

        await PayAsync(services, 1, 25m);
        await RelayAsync(services);

        Assert.Equal(
            ["invoicing", "shipping"],
            Probe(services).Calls.Select(call => call.Module).Order(StringComparer.Ordinal));
        Assert.All(Probe(services).Calls, call =>
        {
            Assert.Equal(new OrderPaidIntegrationEvent(1, 25m), call.Message);
            Assert.Equal("user-42", call.TriggeredByUserId);
        });
        Assert.Equal(OutboxEntryState.Sent, Entry.State);
    }

    [Fact]
    public async Task Continues_the_trace_from_the_publish_activity_to_the_consume_activities()
    {
        var stopped = new ConcurrentQueue<Activity>();
        using var listener = new ActivityListener
        {
            // Both sources, as an app's telemetry does: whether the context restore exists must not depend on other
            // tests' listeners.
            ShouldListenTo = source =>
                source.Name is MessagingTelemetry.ActivitySourceName or ContextTelemetry.ActivitySourceName,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = stopped.Enqueue,
        };
        ActivitySource.AddActivityListener(listener);
        var services = await StartAsync();
        using var request = new Activity("POST /orders/1/pay");
        request.SetIdFormat(ActivityIdFormat.W3C).Start();
        await PayAsync(services, 1, 25m);
        request.Stop();

        await RelayAsync(services);

        var trace = stopped.Where(activity => activity.TraceId == request.TraceId).ToList();
        var publish = Assert.Single(
            trace,
            activity => activity.OperationName == MessagingTelemetry.PublishActivityName);
        var consumes = trace.Where(
            activity => activity.OperationName == MessagingTelemetry.ConsumeActivityName).ToList();
        Assert.Equal(2, consumes.Count);
        Assert.All(consumes, consume =>
        {
            var restore = Assert.Single(trace, activity => activity.SpanId == consume.ParentSpanId);
            Assert.Equal(
                (ContextTelemetry.RestoreActivityName, publish.SpanId),
                (restore.OperationName, restore.ParentSpanId));
        });
        Assert.All(Probe(services).Calls, call => Assert.Equal(request.TraceId, call.TraceId));
    }

    [Fact]
    public async Task Retries_a_failing_subscriber_with_backoff_without_repeating_the_ones_that_handled_it()
    {
        var services = await StartAsync();
        Probe(services).Then("shipping", () => throw new InvalidOperationException("Carrier API unreachable."));

        await PayAsync(services, 1, 25m);
        await RelayAsync(services);

        Assert.Equal((OutboxEntryState.Pending, 1), (Entry.State, Entry.FailedAttempts));
        Assert.Contains("Carrier API unreachable.", Entry.LastError, StringComparison.Ordinal);
        Assert.Equal(0, await RelayAsync(services));

        _time.Advance(TimeSpan.FromSeconds(10));
        await RelayAsync(services);

        Assert.Equal(OutboxEntryState.Sent, Entry.State);
        Assert.Equal(2, Probe(services).CallsOf("shipping").Count);
        Assert.Single(Probe(services).CallsOf("invoicing"));
    }

    [Fact]
    public async Task Sends_again_after_a_crash_between_send_and_mark_and_the_inboxes_skip_the_duplicate()
    {
        var services = await StartAsync(isCrashingOnFirstMarkSent: true);

        await PayAsync(services, 1, 25m);
        await RelayAsync(services);
        Assert.Equal(OutboxEntryState.Pending, Entry.State);

        _time.Advance(TimeSpan.FromSeconds(30));
        await RelayAsync(services);

        Assert.Equal(OutboxEntryState.Sent, Entry.State);
        Assert.Single(Probe(services).CallsOf("shipping"));
        Assert.Single(Probe(services).CallsOf("invoicing"));
    }

    [Fact]
    public async Task Dead_letters_a_message_a_subscriber_rejects_with_the_reason()
    {
        var services = await StartAsync();
        Probe(services).Then("shipping", () => MessageOutcome.Reject(new OrderNotFoundError(1)));

        await PayAsync(services, 1, 25m);
        await RelayAsync(services);

        Assert.Equal(OutboxEntryState.DeadLettered, Entry.State);
        Assert.StartsWith("shipping.orders.order-paid.v1: orders.not-found", Entry.LastError, StringComparison.Ordinal);
        Assert.Single(Probe(services).CallsOf("invoicing"));
    }

    [Fact]
    public async Task Reloads_and_retries_a_subscriber_that_hit_a_concurrency_conflict_within_the_delivery()
    {
        var services = await StartAsync();
        Probe(services).Then("shipping", () => MessageOutcome.Retry(new ConcurrencyConflictError()));

        await PayAsync(services, 1, 25m);
        await RelayAsync(services);

        Assert.Equal(OutboxEntryState.Sent, Entry.State);
        Assert.Equal(2, Probe(services).CallsOf("shipping").Count);
    }

    [Fact]
    public async Task Delivers_the_events_of_one_aggregate_in_publish_order()
    {
        var services = await StartAsync();

        foreach (var amount in new[] { 1m, 2m, 3m })
        {
            await PayAsync(services, 1, amount);
        }

        await RelayAsync(services);

        Assert.Equal(
            [1m, 2m, 3m],
            Probe(services).CallsOf("shipping").Select(call => ((OrderPaidIntegrationEvent)call.Message).Amount));
    }

    [Fact]
    public async Task Relays_in_the_background_as_soon_as_the_save_commits()
    {
        var services = await StartAsync(isRelayInBackground: true);

        await PayAsync(services, 1, 25m);

        await Probe(services).WaitUntilAsync(calls => calls.Count == 2, Bounded, Token);
    }

    /// <summary>Loses the first "sent" update, as if the process died right after the transport confirmed.</summary>
    private sealed class CrashingOutboxStore(
        IOutboxStore inner
    ) : IOutboxStore
    {
        private int _hasCrashed;

        public void Append(MessageEnvelope envelope) => inner.Append(envelope);

        public Task<IReadOnlyList<OutboxMessage>> LeaseBatchAsync(
            int maxCount,
            TimeSpan leaseDuration,
            CancellationToken cancellationToken) =>
            inner.LeaseBatchAsync(maxCount, leaseDuration, cancellationToken);

        public Task MarkSentAsync(IReadOnlyCollection<Guid> messageIds, CancellationToken cancellationToken) =>
            Interlocked.Exchange(ref _hasCrashed, 1) == 0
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
}
