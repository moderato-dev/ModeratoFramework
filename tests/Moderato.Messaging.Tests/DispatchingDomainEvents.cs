using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Domain;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.InProcess;
using Moderato.Messaging.Tests.Fixtures;

namespace Moderato.Messaging.Tests;

public sealed class DispatchingDomainEvents : IDisposable
{
    private readonly FakeTimeProvider _time = new(MessagingTestHost.Start);
    private readonly HandlerScript _script = new();
    private readonly ServiceProvider _provider;

    public DispatchingDomainEvents() =>
        _provider = MessagingTestHost.Services(_time, _script)
            .AddMessaging("orders", m => m
                .Publishes<OrderPaidIntegrationEvent>()
                .Handles<OrderPaid, PublishOrderPaid>()
                .Handles<OrderPaid, CountOrderPaid>()
                .UseInMemoryStores())
            .Build();

    public void Dispose() => _provider.Dispose();

    private async Task DispatchAsync(params IDomainEvent[] events)
    {
        await using var scope = _provider.CreateAsyncScope();
        var outbox = scope.ServiceProvider.GetRequiredKeyedService<IOutbox>("orders");
        await scope.ServiceProvider.GetRequiredService<IDomainEventDispatcher>()
            .DispatchAsync(events, outbox, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Translates_a_domain_event_into_an_integration_event_in_the_outbox()
    {
        await DispatchAsync(new OrderPaid(new OrderId(7), 12.5m));

        var envelope = Assert.Single(_provider.OutboxStore().Entries).Envelope;
        Assert.Equal(MessagingTestHost.OrderPaidType, envelope.Type);
        Assert.Equal("7", envelope.PartitionKey);
    }

    [Fact]
    public async Task Runs_the_events_in_order_and_each_handler_in_registration_order()
    {
        await DispatchAsync(new OrderPaid(new OrderId(1), 1m), new OrderPaid(new OrderId(2), 2m));

        Assert.Equal(
            [
                (nameof(PublishOrderPaid), 1L),
                (nameof(CountOrderPaid), 1L),
                (nameof(PublishOrderPaid), 2L),
                (nameof(CountOrderPaid), 2L)
            ],
            _script.Calls.Select(call => (call.Handler, ((OrderPaid)call.Message).OrderId.Value)));
    }

    [Fact]
    public async Task Skips_an_event_without_handlers()
    {
        await DispatchAsync(new OrderViewed(new OrderId(1)));

        Assert.Empty(_script.Calls);
        Assert.Empty(_provider.OutboxStore().Entries);
    }

    [Fact]
    public async Task Dispatches_nothing_for_no_events()
    {
        await DispatchAsync();

        Assert.Empty(_script.Calls);
    }

    [Fact]
    public async Task Stops_at_the_first_failing_handler_so_nothing_is_saved()
    {
        using var provider = MessagingTestHost.Services(_time, _script)
            .AddMessaging("orders", m => m
                .Publishes<OrderPaidIntegrationEvent>()
                .Handles<OrderPaid, RefuseOrderPaid>()
                .Handles<OrderPaid, CountOrderPaid>()
                .UseInMemoryStores())
            .Build();
        await using var scope = provider.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IDomainEventDispatcher>();

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await dispatcher.DispatchAsync(
            [new OrderPaid(new OrderId(1), 1m)],
            scope.ServiceProvider.GetRequiredKeyedService<IOutbox>("orders"),
            TestContext.Current.CancellationToken));
        Assert.Empty(_script.CallsOf(nameof(CountOrderPaid)));
    }
}
