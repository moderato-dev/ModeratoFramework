using System.Collections.Concurrent;
using Azure.Messaging.ServiceBus;

namespace Moderato.Messaging.AzureServiceBus.Tests.Fixtures;

/// <summary>
/// A sender whose batches hold at most <c>maxMessagesPerBatch</c> messages of at most <c>maxBodyBytes</c> together.
/// </summary>
internal sealed class FakeSender(
    string topic,
    int maxMessagesPerBatch,
    int maxBodyBytes
) : ServiceBusSender
{
    private readonly ConcurrentDictionary<ServiceBusMessageBatch, List<ServiceBusMessage>> _contents = new();

    public string Topic => topic;

    public ConcurrentQueue<IReadOnlyList<ServiceBusMessage>> Sent { get; } = new();

    /// <summary>The next sends throw these, in order.</summary>
    public ConcurrentQueue<Exception> Failures { get; } = new();

    public bool IsDisposed { get; private set; }

    public override ValueTask<ServiceBusMessageBatch> CreateMessageBatchAsync(
        CancellationToken cancellationToken = default)
    {
        var contents = new List<ServiceBusMessage>();
        var batch = ServiceBusModelFactory.ServiceBusMessageBatch(
            maxBodyBytes,
            contents,
            tryAddCallback: message => contents.Count < maxMessagesPerBatch && contents.Sum(
                added => added.Body.ToMemory().Length) + message.Body.ToMemory().Length <= maxBodyBytes);
        _contents[batch] = contents;
        return ValueTask.FromResult(batch);
    }

    public override Task SendMessagesAsync(
        ServiceBusMessageBatch messageBatch,
        CancellationToken cancellationToken = default)
    {
        if (Failures.TryDequeue(out var failure))
        {
            throw failure;
        }

        Sent.Enqueue([.. _contents[messageBatch]]);
        return Task.CompletedTask;
    }

    // The base closes a real AMQP link; an instance made through the mocking constructor has none.
#pragma warning disable CA2215
    public override ValueTask DisposeAsync()
#pragma warning restore CA2215
    {
        IsDisposed = true;
        return ValueTask.CompletedTask;
    }
}

/// <summary>Hands out one <see cref="FakeSender"/> per <c>CreateSender</c> call and keeps them.</summary>
internal sealed class FakeServiceBusClient(
    int maxMessagesPerBatch = 100,
    int maxBodyBytes = 1000
) : ServiceBusClient
{
    public ConcurrentQueue<FakeSender> Senders { get; } = new();

    public IReadOnlyList<FakeSender> SendersOf(string topic) => [.. Senders.Where(sender => sender.Topic == topic)];

    public IReadOnlyList<ServiceBusMessage> SentTo(string topic) =>
        [.. SendersOf(topic).SelectMany(sender => sender.Sent).SelectMany(batch => batch)];

    public override ServiceBusSender CreateSender(string queueOrTopicName)
    {
        var sender = new FakeSender(queueOrTopicName, maxMessagesPerBatch, maxBodyBytes);
        Senders.Enqueue(sender);
        return sender;
    }

    // The base closes a real AMQP connection; an instance made through the mocking constructor has none.
#pragma warning disable CA2215
    public override ValueTask DisposeAsync() => ValueTask.CompletedTask;
#pragma warning restore CA2215
}
