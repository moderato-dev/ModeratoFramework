using System.Text.Json;
using Azure.Messaging.ServiceBus.Administration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moderato.Messaging.InProcess;

namespace Moderato.Messaging.AzureServiceBus.Tests.Emulator;

/// <summary>
/// What the contract does not cover: the generated emulator config, broker duplicate detection and the size limit.
/// </summary>
[Collection(ServiceBusEmulatorGroup.Name)]
[Trait("Category", "servicebus")]
public sealed class RunningOnTheEmulator(
    ServiceBusEmulator emulator
)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Declares_exactly_the_computed_topology_from_the_generated_config()
    {
        var administration = emulator.Administration();
        var expected = Assert.Single(ServiceBusEmulator.StaticTopology.Subscriptions);

        SubscriptionProperties subscription = await administration.GetSubscriptionAsync(
            expected.Topic,
            expected.Name,
            Token);
        TopicProperties topic = await administration.GetTopicAsync(expected.Topic, Token);
        RuleProperties rule = await administration.GetRuleAsync(
            expected.Topic,
            expected.Name,
            ServiceBusTopology.RuleName,
            Token);

        Assert.True(subscription.RequiresSession);
        Assert.Equal(10, subscription.MaxDeliveryCount);
        Assert.True(topic.RequiresDuplicateDetection);
        Assert.Equal(ServiceBusEmulator.LedgerType, Assert.IsType<CorrelationRuleFilter>(rule.Filter).Subject);
    }

    [Fact]
    public async Task Delivers_through_the_entities_of_the_generated_config_without_provisioning()
    {
        using var host = await StartStaticHostAsync();
        var envelope = Ledger(entryId: 7);

        Assert.Empty(await host.Services.GetRequiredService<IMessageTransport>().SendAsync([envelope], Token));
        var (entry, context) = await host.Services.GetRequiredService<LedgerProbe>().Handled.WaitAsync(
            TimeSpan.FromSeconds(60),
            Token);

        Assert.Equal((7, envelope.MessageId), (entry.EntryId, context.MessageId));
        await host.StopAsync(Token);
    }

    [Fact]
    public async Task Drops_a_resend_within_the_duplicate_detection_window()
    {
        await using var client = emulator.Client();
        await using var transport = new ServiceBusTransport(client, NullLogger.Instance);
        var envelope = Ledger(entryId: 8) with { PartitionKey = $"dedupe-{Guid.NewGuid():N}" };
        var subscription = Assert.Single(ServiceBusEmulator.StaticTopology.Subscriptions);

        Assert.Empty(await transport.SendAsync([envelope], Token));
        Assert.Empty(await transport.SendAsync([envelope], Token));

        // AcceptNextSession: the emulator refuses to lock a named session here (SessionCannotBeLocked); nothing else is
        // pending.
        await using var receiver = await client.AcceptNextSessionAsync(
            subscription.Topic,
            subscription.Name,
            cancellationToken: Token);
        Assert.Equal(envelope.PartitionKey, receiver.SessionId);
        var received = await receiver.ReceiveMessagesAsync(maxMessages: 10, TimeSpan.FromSeconds(5), Token);
        Assert.Equal(envelope.MessageId.ToString(), Assert.Single(received).MessageId);
        var more = await receiver.ReceiveMessagesAsync(maxMessages: 10, TimeSpan.FromSeconds(3), Token);
        Assert.Empty(more);
        await receiver.CompleteMessageAsync(received[0], Token);
    }

    [Fact]
    public async Task Reports_a_message_beyond_the_size_limit_as_a_permanent_failure()
    {
        await using var client = emulator.Client();
        await using var transport = new ServiceBusTransport(client, NullLogger.Instance);
        var tooLarge = Ledger(entryId: 9) with { Body = new byte[300 * 1024] };

        var failure = Assert.Single(await transport.SendAsync([tooLarge], Token));

        Assert.True(failure.IsPermanent, failure.Error);
    }

    private async Task<IHost> StartStaticHostAsync()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:servicebus"] = emulator.ConnectionString });
        builder.Services.AddSingleton(new LedgerProbe());
        builder.Services.AddMessaging("ledger", m => m.Publishes<LedgerEntryPosted>().UseInMemoryStores());
        builder.Services.AddMessaging(
            "reporting",
            m => m.On<LedgerEntryPosted>().HandleWith<LedgerHandler>().UseInMemoryStores());
        builder.AddModeratoMessaging(m => m
            .UseAzureServiceBus(options =>
            {
                options.ConnectionStringName = "servicebus";
                options.Topology.MessageTimeToLive = TimeSpan.FromHours(1);
                options.Topology.DuplicateDetectionWindow = TimeSpan.FromMinutes(5);
            })
            .ConfigureRelay(options => options.IsEnabled = false));
        var host = builder.Build();
        Assert.Empty(
            host.Services.GetRequiredService<ServiceBusTopology>().FindDifferences(
                ServiceBusEmulator.StaticTopology.ToJson()));
        await host.StartAsync(Token);
        return host;
    }

    private static MessageEnvelope Ledger(int entryId) => new()
    {
        MessageId = Guid.CreateVersion7(),
        Type = ServiceBusEmulator.LedgerType,
        Source = "ledger",
        OccurredAt = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero),
        Body = JsonSerializer.SerializeToUtf8Bytes(new LedgerEntryPosted(entryId), JsonSerializerOptions.Web),
    };
}
