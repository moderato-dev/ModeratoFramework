using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.InProcess;
using Moderato.Messaging.Tests.Fixtures;

namespace Moderato.Messaging.Tests;

public sealed class SchedulingATimeoutOnAnEvent
{
    private const string Subscription = "orders.sales.order-placed.v1";

    private readonly FakeTimeProvider _time = new(MessagingTestHost.Start);
    private readonly HandlerScript _script = new();
    private readonly RecordingJobScheduler _jobs = new();

    private IServiceCollection Services(Action<ModuleMessagingBuilder> configure) =>
        MessagingTestHost.Services(_time, _script)
            .AddSingleton<IJobScheduler>(_jobs)
            .AddMessaging("orders", m =>
            {
                configure(m);
                m.UseInMemoryStores();
            });

    private static void ExpireOrder(ModuleMessagingBuilder m) =>
        m.On<OrderPlacedIntegrationEvent>().ScheduleTimeout<ExpireOrderJob, ExpireOrderArgs>(
            e => new(e.OrderId),
            e => e.ExpiresAt,
            e => e.OrderId);

    [Fact]
    public void Lists_the_timeout_as_the_modules_subscription_to_the_event_with_its_job()
    {
        var registry = Services(ExpireOrder).Build().GetRequiredService<IMessagingRegistry>();

        var subscription = Assert.Single(registry.Subscriptions);
        Assert.Equal(Subscription, subscription.Name);
        Assert.Equal(OrderPlacedIntegrationEvent.MessageType, subscription.MessageType);
        Assert.Equal(typeof(OrderPlacedIntegrationEvent), subscription.EventType);
        Assert.Equal(typeof(ExpireOrderJob), subscription.TimeoutJob);
    }

    [Fact]
    public void Leaves_the_timeout_job_empty_on_a_handler_subscription()
    {
        var registry = MessagingTestHost.Services(
            _time,
            _script).AddSample().Build().GetRequiredService<IMessagingRegistry>();

        Assert.All(registry.Subscriptions, subscription => Assert.Null(subscription.TimeoutJob));
    }

    [Fact]
    public async Task Schedules_the_job_at_the_due_time_deduplicated_by_job_name_and_correlation()
    {
        using var provider = Services(ExpireOrder)
            .AddModeratoMessaging(m => m.UseTransport(_ => new RecordingTransport()))
            .Build();
        var envelope = new MessageEnvelope
        {
            MessageId = Guid.CreateVersion7(MessagingTestHost.Start),
            Type = OrderPlacedIntegrationEvent.MessageType,
            Source = "sales",
            OccurredAt = MessagingTestHost.Start,
            Body = Encoding.UTF8.GetBytes("""{"orderId":7,"expiresAt":"2026-12-10T09:15:00+00:00"}"""),
            Headers = new Dictionary<string, string>(),
        };

        var result = await provider.GetRequiredService<IMessagePump>().DeliverAsync(
            Subscription,
            envelope,
            1,
            TestContext.Current.CancellationToken);

        Assert.Equal(DeliveryStatus.Handled, result.Status);
        Assert.Equal(
            new ScheduledCall(
                new ExpireOrderArgs(new OrderId(7)),
                MessagingTestHost.Start.AddMinutes(15),
                "orders.expire-order:7"),
            Assert.Single(_jobs.Calls));
    }

    [Fact]
    public void Counts_as_the_modules_one_subscription_to_the_event() =>
        Assert.Throws<InvalidOperationException>(() => Services(m =>
        {
            ExpireOrder(m);
            m.On<OrderPlacedIntegrationEvent>().ScheduleTimeout<ExpireOrderJob, ExpireOrderArgs>(
                e => new(e.OrderId),
                e => e.ExpiresAt,
                e => e.OrderId);
        }));

    [Fact]
    public void Refuses_a_timeout_after_a_handler_on_the_same_event() =>
        Assert.Throws<InvalidOperationException>(() => Services(m =>
        {
            m.On<OrderPlacedIntegrationEvent>().HandleWith<NotifyOrderPlaced>();
            ExpireOrder(m);
        }));

    [Fact]
    public async Task Passes_a_due_time_in_the_past_to_the_scheduler_as_it_is()
    {
        using var provider = Services(ExpireOrder).AddModeratoMessaging(
            m => m.UseTransport(_ => new RecordingTransport())).Build();

        var result = await DeliverAsync(provider, """{"orderId":7,"expiresAt":"2026-12-01T00:00:00+00:00"}""");

        Assert.Equal(DeliveryStatus.Handled, result.Status);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), Assert.Single(_jobs.Calls).RunAt);
    }

    [Fact]
    public async Task Throws_naming_the_subscription_when_the_correlation_is_empty()
    {
        using var provider = Services(m => m.On<OrderPlacedIntegrationEvent>()
            .ScheduleTimeout<ExpireOrderJob, ExpireOrderArgs>(e => new(e.OrderId), e => e.ExpiresAt, _ => ""))
            .AddModeratoMessaging(m => m.UseTransport(_ => new RecordingTransport()))
            .Build();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => DeliverAsync(provider, """{"orderId":7,"expiresAt":"2026-12-10T09:15:00+00:00"}"""));

        Assert.Contains(Subscription, error.Message, StringComparison.Ordinal);
        Assert.Empty(_jobs.Calls);
    }

    [Fact]
    public async Task Throws_when_the_correlation_is_only_whitespace()
    {
        using var provider = Services(m => m.On<OrderPlacedIntegrationEvent>()
            .ScheduleTimeout<ExpireOrderJob, ExpireOrderArgs>(e => new(e.OrderId), e => e.ExpiresAt, _ => "  "))
            .AddModeratoMessaging(m => m.UseTransport(_ => new RecordingTransport()))
            .Build();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => DeliverAsync(provider, """{"orderId":7,"expiresAt":"2026-12-10T09:15:00+00:00"}"""));

        Assert.Contains(Subscription, error.Message, StringComparison.Ordinal);
        Assert.Empty(_jobs.Calls);
    }

    private static Task<DeliveryResult> DeliverAsync(IServiceProvider provider, string body) =>
        provider.GetRequiredService<IMessagePump>().DeliverAsync(Subscription, new MessageEnvelope
        {
            MessageId = Guid.CreateVersion7(MessagingTestHost.Start),
            Type = OrderPlacedIntegrationEvent.MessageType,
            Source = "sales",
            OccurredAt = MessagingTestHost.Start,
            Body = Encoding.UTF8.GetBytes(body),
            Headers = new Dictionary<string, string>(),
        }, 1, TestContext.Current.CancellationToken);

    [Fact]
    public void Rejects_a_job_of_another_module()
    {
        var error = Assert.Throws<ArgumentException>(() => Services(m =>
            m.On<OrderPlacedIntegrationEvent>().ScheduleTimeout<ArchiveOrderJob, ExpireOrderArgs>(
                e => new(e.OrderId),
                e => e.ExpiresAt,
                e => e.OrderId)));

        Assert.Contains("orders.", error.Message, StringComparison.Ordinal);
    }
}
