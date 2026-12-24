using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moderato.EntityFrameworkCore.Outbox.Tests.Fixtures;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.InProcess;

namespace Moderato.EntityFrameworkCore.Outbox.Tests;

/// <summary>
/// End to end on SQL Server: the orders module commits an order and its integration event in one save; the relay sends
/// it in-process; the shipping module's handler records a shipment in its own DbContext, deduplicated by its inbox.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RelayingFromOneModuleToAnother(
    OutboxDatabase database
) : IClassFixture<OutboxDatabase>,
    IAsyncDisposable
{
    private const string OrderPlaced = "orders.order-placed.v1";
    private const string ShippingSubscription = "shipping." + OrderPlaced;
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(30);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
    private readonly ShippingProbe _probe = new();
    private readonly List<IHost> _hosts = [];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var host in _hosts)
        {
            await host.StopAsync(CancellationToken.None);
            host.Dispose();
        }
    }

    [Fact]
    public async Task Delivers_a_committed_event_to_the_other_modules_handler_and_removes_it_from_the_outbox()
    {
        await database.Database.ResetAsync(cancellationToken: Token);
        var services = await StartAsync();
        await PlaceOrderAsync(services, orderId: 1, amount: 25m);

        Assert.Equal(1, await RelayAsync(services));

        Assert.Equal(1, await CountShipmentsAsync(orderId: 1));
        Assert.Equal(0, await CountAsync("SELECT COUNT(*) FROM orders.OutboxMessages"));
        Assert.Equal(
            1,
            await CountAsync(
                $"SELECT COUNT(*) FROM shipping.InboxMessages WHERE Subscription = '{ShippingSubscription}'"));
    }

    [Fact]
    public async Task Sends_again_after_a_crash_between_send_and_mark_and_ships_once()
    {
        await database.Database.ResetAsync(cancellationToken: Token);
        var services = await StartAsync(isCrashingOnFirstMarkSent: true);
        await PlaceOrderAsync(services, orderId: 2, amount: 10m);

        await RelayAsync(services);                       // sent, then "crashes" before marking it sent
        Assert.Equal(0, await RelayAsync(services));      // still leased: nobody sends it meanwhile
        _time.Advance(Lease);
        Assert.Equal(1, await RelayAsync(services));      // lease expired: sent again, the inbox skips it

        Assert.Equal(1, await CountShipmentsAsync(orderId: 2));
        Assert.Equal(1, _probe.CallsFor(orderId: 2));
        Assert.Equal(0, await CountAsync("SELECT COUNT(*) FROM orders.OutboxMessages"));
    }

    [Fact]
    public async Task Never_sends_a_message_twice_when_two_relays_run_at_once()
    {
        await database.Database.ResetAsync(cancellationToken: Token);
        var first = await StartAsync(batchSize: 3);
        var second = await StartAsync(batchSize: 3);
        for (var orderId = 100; orderId < 120; orderId++)
            await PlaceOrderAsync(first, orderId, amount: 1m);

        var leased = await Task.WhenAll(DrainAsync(first), DrainAsync(second));

        Assert.Equal(20, leased.Sum());
        Assert.Equal(20, await CountAsync("SELECT COUNT(*) FROM shipping.Shipments"));
        Assert.Equal(20, _probe.TotalCalls);
        Assert.Equal(0, await CountAsync("SELECT COUNT(*) FROM orders.OutboxMessages"));
    }

    [Fact]
    public async Task Fails_a_concurrent_duplicate_delivery_and_skips_it_as_a_duplicate_on_redelivery()
    {
        await database.Database.ResetAsync(cancellationToken: Token);
        var services = await StartAsync();
        var pump = services.GetRequiredService<IMessagePump>();
        var envelope = new MessageEnvelope
        {
            MessageId = Guid.CreateVersion7(_time.GetUtcNow()),
            Type = OrderPlaced,
            Source = "orders",
            OccurredAt = _time.GetUtcNow(),
            Body = """{"orderId":7,"amount":12.5}"""u8.ToArray(),
        };
        _probe.HoldUntilBothArrive();

        var deliveries = new[] {
            pump.DeliverAsync(ShippingSubscription, envelope, 1, Token),
            pump.DeliverAsync(ShippingSubscription, envelope, 1, Token)
        };
        await Assert.ThrowsAsync<DbUpdateException>(() => Task.WhenAll(deliveries));

        Assert.Equal(
            [DeliveryStatus.Handled],
            deliveries.Where(d => d.IsCompletedSuccessfully).Select(d => d.Result.Status));
        Assert.Equal(
            [typeof(DbUpdateException)],
            deliveries.Where(d => d.IsFaulted).Select(d => d.Exception!.InnerException!.GetType()));
        Assert.Equal(
            DeliveryStatus.Duplicate,
            (await pump.DeliverAsync(ShippingSubscription, envelope, 2, Token)).Status);
        Assert.Equal(1, await CountShipmentsAsync(orderId: 7));
    }

    private async Task<IServiceProvider> StartAsync(bool isCrashingOnFirstMarkSent = false, int batchSize = 100)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddSingleton<TimeProvider>(_time);
        builder.Services.AddSingleton(_probe);
        builder.Services.AddDbContext<OrdersDbContext>(options => options.UseSqlServer(database.ConnectionString));
        builder.Services.AddDbContext<ShippingDbContext>(options => options.UseSqlServer(database.ConnectionString));
        builder.Services.AddMessaging("orders", m => m
            .Publishes<OrderPlacedIntegrationEvent>()
            .UseEntityFrameworkOutbox<OrdersDbContext>());
        builder.Services.AddMessaging("shipping", m => m
            .On<OrderPlacedIntegrationEvent>().HandleWith<ShipOrder>()
            .UseEntityFrameworkOutbox<ShippingDbContext>());
        if (isCrashingOnFirstMarkSent)
            CrashOnFirstMarkSent(builder.Services, "orders");
        builder.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(options =>
        {
            options.IsEnabled = false;
            options.BatchSize = batchSize;
            options.LeaseDuration = Lease;
        }));
        var host = builder.Build();
        _hosts.Add(host);
        await host.StartAsync(Token);
        return host.Services;
    }

    private static async Task PlaceOrderAsync(IServiceProvider services, long orderId, decimal amount)
    {
        await using var request = services.CreateAsyncScope();
        var db = request.ServiceProvider.GetRequiredService<OrdersDbContext>();
        db.Orders.Add(new OrderRow { Id = orderId, Amount = amount });
        request.ServiceProvider.GetRequiredKeyedService<IOutbox>("orders")
            .Publish(new OrderPlacedIntegrationEvent(orderId, amount), orderId.ToString(CultureInfo.InvariantCulture));
        await db.SaveChangesAsync(Token);
    }

    private static Task<int> RelayAsync(IServiceProvider services) =>
        services.GetRequiredService<OutboxRelay>().RelayOnceAsync(Token);

    private static async Task<int> DrainAsync(IServiceProvider services)
    {
        var total = 0;
        for (var leased = await RelayAsync(services); leased > 0; leased = await RelayAsync(services))
            total += leased;
        return total;
    }

    private static void CrashOnFirstMarkSent(IServiceCollection services, string module)
    {
        var original = services.Single(d => d.ServiceType == typeof(IOutboxStore) && Equals(d.ServiceKey, module));
        services.Remove(original);
        var crash = new CrashOnce();
        services.AddKeyedScoped<IOutboxStore>(module, (provider, key) =>
            new CrashingOnFirstMarkSent((IOutboxStore)original.KeyedImplementationFactory!(provider, key), crash));
    }

    private Task<int> CountShipmentsAsync(long orderId) =>
        Sql.ScalarAsync<int>(
            database.ConnectionString,
            "SELECT COUNT(*) FROM shipping.Shipments WHERE OrderId = @id",
            ("@id", orderId));

    private Task<int> CountAsync(string query) => Sql.ScalarAsync<int>(database.ConnectionString, query);

    private sealed class CrashOnce
    {
        private int _isCrashed;

        public bool TryCrash() => Interlocked.Exchange(ref _isCrashed, 1) == 0;
    }

    private sealed class CrashingOnFirstMarkSent(
        IOutboxStore inner,
        CrashOnce crash
    ) : IOutboxStore
    {
        public void Append(MessageEnvelope envelope) => inner.Append(envelope);

        public Task<IReadOnlyList<OutboxMessage>> LeaseBatchAsync(
            int maxCount,
            TimeSpan leaseDuration,
            CancellationToken cancellationToken) =>
            inner.LeaseBatchAsync(maxCount, leaseDuration, cancellationToken);

        public Task MarkSentAsync(IReadOnlyCollection<Guid> messageIds, CancellationToken cancellationToken) =>
            crash.TryCrash()
                ? throw new InvalidOperationException("The relay crashed before marking the batch sent.")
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

/// <summary>
/// Counts handler runs per order; can hold two concurrent runs until both arrived (before they save).
/// </summary>
public sealed class ShippingProbe
{
    private readonly ConcurrentDictionary<long, int> _calls = new();
    private TaskCompletionSource? _bothArrived;
    private int _arrived;

    public int TotalCalls => _calls.Values.Sum();

    public int CallsFor(long orderId) => _calls.GetValueOrDefault(orderId);

    public void HoldUntilBothArrive() =>
        _bothArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task ArriveAsync(long orderId, CancellationToken cancellationToken)
    {
        _calls.AddOrUpdate(orderId, 1, (_, count) => count + 1);
        if (_bothArrived is not { } gate)
            return;

        if (Interlocked.Increment(ref _arrived) == 2)
            gate.TrySetResult();
        await gate.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
    }
}

/// <summary>
/// The shipping module's handler: one shipment per order, saved with the inbox row in one SaveChanges.
/// </summary>
public sealed class ShipOrder(
    ShippingDbContext db,
    ShippingProbe probe
) : IIntegrationEventHandler<OrderPlacedIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        OrderPlacedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        await probe.ArriveAsync(integrationEvent.OrderId, cancellationToken);
        db.Shipments.Add(new ShipmentRow { OrderId = integrationEvent.OrderId, Amount = integrationEvent.Amount });
        await db.SaveChangesAsync(cancellationToken);
        return MessageOutcome.Handled;
    }
}
