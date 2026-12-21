using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Messaging.Contract;
using Moderato.Messaging.InProcess;

namespace Moderato.Messaging.AzureServiceBus.Tests.Emulator;

/// <summary>
/// The Azure Service Bus transport passes the transport contract against the emulator. Each host provisions the
/// topology of its own registry (the contract registers modules per test) after the fixture deleted what an earlier
/// test left.
/// </summary>
[Collection(ServiceBusEmulatorGroup.Name)]
[Trait("Category", "servicebus")]
public sealed class AzureServiceBusTransport(
    ServiceBusEmulator emulator
) : MessageTransportContract
{
    protected override TimeSpan DeliveryTimeout => TimeSpan.FromSeconds(60);

    protected override async Task<IMessagingContractHost> StartHostAsync(
        Action<IServiceCollection> configureModules,
        CancellationToken cancellationToken)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:servicebus"] = emulator.ConnectionString,
            ["ConnectionStrings:servicebus-admin"] = emulator.AdministrationConnectionString,
        });
        configureModules(builder.Services);
        builder.AddModeratoMessaging(m => m
            .UseAzureServiceBus(options =>
            {
                options.ConnectionStringName = "servicebus";
                options.AdministrationConnectionStringName = "servicebus-admin";
                options.IsProvisioningEnabled = true;
                options.Topology.MessageTimeToLive = TimeSpan.FromHours(1);
                options.Topology.DuplicateDetectionWindow = TimeSpan.FromMinutes(5);
                options.RetryBaseDelay = TimeSpan.FromMilliseconds(100);
                options.RetryMaxDelay = TimeSpan.FromSeconds(1);
            })
            .ConfigureRelay(options => options.IsEnabled = false));
        var host = builder.Build();
        await emulator.ResetAsync(host.Services.GetRequiredService<ServiceBusTopology>(), cancellationToken);
        await host.StartAsync(cancellationToken);
        return new ContractHost(host);
    }

    protected override void UseStores(ModuleMessagingBuilder messaging) => messaging.UseInMemoryStores();

    /// <summary>
    /// The broker dead-letters after a successful send: the message is in the DLQ of its subscription, with the reason.
    /// </summary>
    protected override async Task AssertDeadLetteredAsync(
        IMessagingContractHost host,
        MessageEnvelope envelope,
        IReadOnlyList<SendFailure> permanentFailures,
        string reason)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(envelope);
        Assert.DoesNotContain(permanentFailures, failure => failure.MessageId == envelope.MessageId);
        var subscription = Assert.Single(
            host.Services.GetRequiredService<ServiceBusTopology>().Subscriptions,
            subscription => subscription.MessageType == envelope.Type);

        await using var client = emulator.Client();
        await using var receiver = client.CreateReceiver(
            subscription.Topic,
            subscription.Name,
            new ServiceBusReceiverOptions { SubQueue = SubQueue.DeadLetter });
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(DeliveryTimeout);
        while (true)
        {
            var message = await receiver.ReceiveMessageAsync(TimeSpan.FromSeconds(5), deadline.Token);
            if (message?.MessageId == envelope.MessageId.ToString())
            {
                Assert.Contains(reason, message.DeadLetterErrorDescription, StringComparison.Ordinal);
                Assert.Equal(DeliveryStatus.Rejected.ToString(), message.DeadLetterReason);
                return;
            }
        }
    }

    private sealed class ContractHost(
        IHost host
    ) : IMessagingContractHost
    {
        public IServiceProvider Services => host.Services;

        public async ValueTask DisposeAsync()
        {
            await host.StopAsync(CancellationToken.None);
            host.Dispose();
        }
    }
}
