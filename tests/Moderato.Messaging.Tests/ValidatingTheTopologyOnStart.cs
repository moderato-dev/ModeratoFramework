using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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
        return await Assert.ThrowsAsync<InvalidOperationException>(() => host.StartAsync(TestContext.Current.CancellationToken));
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
}
