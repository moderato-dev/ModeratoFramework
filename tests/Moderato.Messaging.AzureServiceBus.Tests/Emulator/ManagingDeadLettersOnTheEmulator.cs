using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.InProcess;

namespace Moderato.Messaging.AzureServiceBus.Tests.Emulator;

/// <summary>
/// <see cref="IDeadLetters"/> against the emulator, with a host that is built but not started: no processor settles
/// what the tests dead-letter.
/// </summary>
[Collection(ServiceBusEmulatorGroup.Name)]
[Trait("Category", "servicebus")]
public sealed class ManagingDeadLettersOnTheEmulator(
    ServiceBusEmulator emulator
)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lists_a_dead_letter_with_type_reason_and_attempts_and_reads_its_content()
    {
        using var host = Build();
        var envelope = await DeadLetterAsync(entryId: 21, reason: "Rejected", description: "no such ledger");

        var entry = Assert.Single(
            await host.Services.GetRequiredService<IDeadLetters>().ListAsync(100, Token),
            e => e.Id.EndsWith("/" + envelope.Sequence, StringComparison.Ordinal));
        var content = await host.Services.GetRequiredService<IDeadLetters>().GetContentAsync(entry.Id, Token);

        Assert.Equal(
            (ServiceBusEmulator.LedgerType, "Rejected: no such ledger", "ledger"),
            (entry.Type, entry.Error, entry.Source));
        Assert.Contains("\"entryId\":21", content!.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Replays_inside_the_duplicate_detection_window_with_the_original_envelope_id_and_only_once()
    {
        using var host = Build();
        var deadLetters = host.Services.GetRequiredService<IDeadLetters>();
        var dead = await DeadLetterAsync(entryId: 22, reason: "Rejected", description: "x");
        var id = Id(dead.Sequence);

        Assert.True(await deadLetters.ReplayAsync(id, Token));
        Assert.False(await deadLetters.ReplayAsync(id, Token));

        var subscription = Assert.Single(ServiceBusEmulator.StaticTopology.Subscriptions);
        await using var client = emulator.Client();
        await using var receiver = await client.AcceptSessionAsync(
            subscription.Topic,
            subscription.Name,
            dead.SessionId,
            cancellationToken: Token);
        var message = Assert.Single(await receiver.ReceiveMessagesAsync(10, TimeSpan.FromSeconds(10), Token));
        Assert.NotEqual(dead.Envelope.MessageId.ToString(), message.MessageId);
        Assert.True(ServiceBusEnvelopes.TryRead(message, out var read, out _));
        Assert.Equal(dead.Envelope.MessageId, read.MessageId);
        await receiver.CompleteMessageAsync(message, Token);
    }

    [Fact]
    public async Task Discards_once()
    {
        using var host = Build();
        var deadLetters = host.Services.GetRequiredService<IDeadLetters>();
        var dead = await DeadLetterAsync(entryId: 23, reason: "Rejected", description: "x");

        Assert.True(await deadLetters.DiscardAsync(Id(dead.Sequence), Token));
        Assert.False(await deadLetters.DiscardAsync(Id(dead.Sequence), Token));
        Assert.Null(await deadLetters.GetContentAsync(Id(dead.Sequence), Token));
    }

    private static string Id(long sequence)
    {
        var subscription = Assert.Single(ServiceBusEmulator.StaticTopology.Subscriptions);
        return $"{subscription.Topic}/{subscription.Name}/{sequence}";
    }

    private IHost Build()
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
        return builder.Build();
    }

    private async Task<(MessageEnvelope Envelope, long Sequence, string SessionId)> DeadLetterAsync(
        int entryId,
        string reason,
        string description)
    {
        var envelope = new MessageEnvelope
        {
            MessageId = Guid.CreateVersion7(),
            Type = ServiceBusEmulator.LedgerType,
            Source = "ledger",
            OccurredAt = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero),
            Body = JsonSerializer.SerializeToUtf8Bytes(new LedgerEntryPosted(entryId), JsonSerializerOptions.Web),
            PartitionKey = $"dead-{Guid.NewGuid():N}",
        };
        var subscription = Assert.Single(ServiceBusEmulator.StaticTopology.Subscriptions);
        await using var client = emulator.Client();
        await using (var sender = client.CreateSender(subscription.Topic))
        {
            await sender.SendMessageAsync(ServiceBusEnvelopes.ToMessage(envelope), Token);
        }

        // AcceptNextSession: the emulator refuses to lock a named session here (SessionCannotBeLocked).
        await using var receiver = await client.AcceptNextSessionAsync(
            subscription.Topic,
            subscription.Name,
            cancellationToken: Token);
        var message = Assert.Single(await receiver.ReceiveMessagesAsync(10, TimeSpan.FromSeconds(10), Token));
        await receiver.DeadLetterMessageAsync(message, reason, description, Token);
        var sequence = message.SequenceNumber;

        // The dead-lettered copy gets its own sequence number: read it from the DLQ.
        await using var dlq = client.CreateReceiver(
            subscription.Topic,
            subscription.Name,
            new ServiceBusReceiverOptions { SubQueue = SubQueue.DeadLetter });
        var peeked = (await dlq.PeekMessagesAsync(500, cancellationToken: Token))
            .Single(m => m.MessageId == envelope.MessageId.ToString());
        return (envelope, peeked.SequenceNumber, envelope.PartitionKey!);
    }
}
