using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.InProcess;
using Moderato.Messaging.Tests.Fixtures;

namespace Moderato.Messaging.Tests;

public sealed class ValidatingTheTopologyOnStart
{
    private static async Task<InvalidOperationException> StartFailsAsync(Action<HostApplicationBuilder> configure)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddSingleton(new HandlerScript());
        configure(builder);
        using var host = builder.Build();
        return await Assert.ThrowsAsync<InvalidOperationException>(
            () => host.StartAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Fails_without_a_transport()
    {
        var error = await StartFailsAsync(builder =>
        {
            builder.Services.AddMessaging("orders", m => m.Publishes<OrderPaidIntegrationEvent>().UseInMemoryStores());
            builder.AddModeratoMessaging(_ => { });
        });

        Assert.Contains("transport", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_a_second_transport() =>
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddModeratoMessaging(m => m
            .UseTransport(_ => new RecordingTransport())
            .UseTransport(_ => new RecordingTransport())));

    [Fact]
    public async Task Fails_when_a_publishing_module_has_no_outbox_store()
    {
        var error = await StartFailsAsync(builder =>
        {
            builder.Services.AddMessaging("orders", m => m.Publishes<OrderPaidIntegrationEvent>());
            builder.AddModeratoMessaging(m => m.UseTransport(_ => new RecordingTransport()));
        });

        Assert.Contains("orders", error.Message, StringComparison.Ordinal);
        Assert.Contains("IOutboxStore", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fails_when_a_subscribing_module_has_no_inbox_store()
    {
        var error = await StartFailsAsync(builder =>
        {
            builder.Services.AddMessaging("shipping", m => m.On<OrderPaidIntegrationEvent>().HandleWith<ShipOrder>());
            builder.AddModeratoMessaging(m => m.UseTransport(_ => new RecordingTransport()));
        });

        Assert.Contains("shipping", error.Message, StringComparison.Ordinal);
        Assert.Contains("IInboxStore", error.Message, StringComparison.Ordinal);
    }

    private static void ExpireOrder(HostApplicationBuilder builder) =>
        builder.Services.AddMessaging("orders", m => m
            .On<OrderPlacedIntegrationEvent>().ScheduleTimeout<ExpireOrderJob, ExpireOrderArgs>(
                e => new(e.OrderId),
                e => e.ExpiresAt,
                e => e.OrderId)
            .UseInMemoryStores());

    [Fact]
    public async Task Fails_when_a_timeout_has_no_job_scheduler()
    {
        var error = await StartFailsAsync(builder =>
        {
            ExpireOrder(builder);
            builder.AddModeratoMessaging(m => m.UseTransport(_ => new RecordingTransport()));
        });

        Assert.Contains("orders.sales.order-placed.v1", error.Message, StringComparison.Ordinal);
        Assert.Contains("IJobScheduler", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fails_naming_the_job_registry_when_a_scheduler_is_registered_without_the_jobs_runtime()
    {
        var error = await StartFailsAsync(builder =>
        {
            ExpireOrder(builder);
            builder.Services.AddSingleton<IJobScheduler>(new RecordingJobScheduler());
            builder.AddModeratoMessaging(m => m.UseTransport(_ => new RecordingTransport()));
        });

        Assert.Contains("IJobRegistry", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Starts_a_send_only_host_with_timeout_subscriptions_but_no_jobs_runtime()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        ExpireOrder(builder);
        builder.Services.AddSingleton(new MessageReceiving(IsEnabled: false, IsCrossProcess: true));
        builder.AddModeratoMessaging(m => m.UseTransport(_ => new RecordingTransport()));
        using var host = builder.Build();

        await host.StartAsync(TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Fails_when_the_job_of_a_timeout_is_not_registered()
    {
        var error = await StartFailsAsync(builder =>
        {
            ExpireOrder(builder);
            builder.Services.AddSingleton<IJobScheduler>(new RecordingJobScheduler());
            builder.Services.AddSingleton<IJobRegistry>(new FixedJobRegistry("orders.other-job"));
            builder.AddModeratoMessaging(m => m.UseTransport(_ => new RecordingTransport()));
        });

        Assert.Contains("orders.expire-order", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Starts_when_the_job_of_a_timeout_is_registered()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        ExpireOrder(builder);
        builder.Services.AddSingleton<IJobScheduler>(new RecordingJobScheduler());
        builder.Services.AddSingleton<IJobRegistry>(new FixedJobRegistry(ExpireOrderJob.Name));
        builder.AddModeratoMessaging(m => m.UseTransport(_ => new RecordingTransport()));
        using var host = builder.Build();

        await host.StartAsync(TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }
}
