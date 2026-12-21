using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging.Abstractions;
using Moderato.Messaging.AzureServiceBus.Tests.Fixtures;

namespace Moderato.Messaging.AzureServiceBus.Tests;

public sealed class SendingToTopics : IAsyncDisposable
{
    private readonly List<ServiceBusTransport> _transports = [];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var transport in _transports)
        {
            await transport.DisposeAsync();
        }
    }

    [Fact]
    public async Task Sends_each_message_to_the_topic_of_its_types_module()
    {
        await using var client = new FakeServiceBusClient();

        var failures = await Transport(client).SendAsync(
            [Envelope("payments.payment-succeeded.v1"), Envelope("orders.order-paid.v1")],
            Token);

        Assert.Empty(failures);
        Assert.Equal("payments.payment-succeeded.v1", Assert.Single(client.SentTo("payments")).Subject);
        Assert.Equal("orders.order-paid.v1", Assert.Single(client.SentTo("orders")).Subject);
    }

    [Fact]
    public async Task Sends_the_messages_of_a_topic_in_batch_order()
    {
        await using var client = new FakeServiceBusClient();
        MessageEnvelope[] batch = [.. Enumerable.Range(1, 5).Select(_ => Envelope("payments.payment-succeeded.v1"))];

        await Transport(client).SendAsync(batch, Token);

        Assert.Equal(
            batch.Select(envelope => envelope.MessageId.ToString()),
            client.SentTo("payments").Select(message => message.MessageId));
    }

    [Fact]
    public async Task Reuses_one_sender_per_topic()
    {
        await using var client = new FakeServiceBusClient();
        var transport = Transport(client);

        await transport.SendAsync([Envelope("payments.payment-succeeded.v1")], Token);
        await transport.SendAsync([Envelope("payments.payment-succeeded.v1")], Token);

        Assert.Single(client.SendersOf("payments"));
        Assert.Equal(2, client.SentTo("payments").Count);
    }

    [Fact]
    public async Task Splits_a_batch_where_the_size_limit_is_reached_and_keeps_the_order()
    {
        await using var client = new FakeServiceBusClient(maxMessagesPerBatch: 2);
        MessageEnvelope[] batch = [.. Enumerable.Range(1, 5).Select(_ => Envelope("payments.payment-succeeded.v1"))];

        var failures = await Transport(client).SendAsync(batch, Token);

        Assert.Empty(failures);
        Assert.Equal([2, 2, 1], Assert.Single(client.SendersOf("payments")).Sent.Select(sent => sent.Count));
        Assert.Equal(
            batch.Select(envelope => envelope.MessageId.ToString()),
            client.SentTo("payments").Select(message => message.MessageId));
    }

    [Fact]
    public async Task Reports_a_message_too_large_for_an_empty_batch_as_permanent_and_sends_the_others()
    {
        await using var client = new FakeServiceBusClient(maxBodyBytes: 100);
        var tooLarge = Envelope("payments.payment-succeeded.v1") with { Body = new byte[101] };
        var small = Envelope("payments.payment-succeeded.v1");

        var failures = await Transport(client).SendAsync([tooLarge, small], Token);

        var failure = Assert.Single(failures);
        Assert.Equal((tooLarge.MessageId, true), (failure.MessageId, failure.IsPermanent));
        Assert.Contains("too large", failure.Error, StringComparison.Ordinal);
        Assert.Equal(small.MessageId.ToString(), Assert.Single(client.SentTo("payments")).MessageId);
    }

    [Fact]
    public async Task Reports_every_message_of_a_failed_batch_as_transient()
    {
        await using var client = new FakeServiceBusClient();
        var transport = Transport(client);
        await transport.SendAsync([Envelope("payments.payment-succeeded.v1")], Token);
        client.SendersOf("payments")[0].Failures.Enqueue(
            new ServiceBusException("Busy.", ServiceBusFailureReason.ServiceBusy));
        MessageEnvelope[] batch = [
            Envelope("payments.payment-succeeded.v1"),
            Envelope("payments.payment-succeeded.v1")
        ];

        var failures = await transport.SendAsync(batch, Token);

        Assert.Equal(
            batch.Select(envelope => (envelope.MessageId, false)),
            failures.Select(failure => (failure.MessageId, failure.IsPermanent)));
        Assert.All(failures, failure => Assert.Contains("ServiceBusy", failure.Error, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Reports_a_single_message_the_broker_finds_too_large_as_permanent()
    {
        await using var client = new FakeServiceBusClient();
        var transport = Transport(client);
        await transport.SendAsync([Envelope("payments.payment-succeeded.v1")], Token);
        client.SendersOf("payments")[0].Failures.Enqueue(
            new ServiceBusException("Too big.", ServiceBusFailureReason.MessageSizeExceeded));
        var envelope = Envelope("payments.payment-succeeded.v1");

        var failure = Assert.Single(await transport.SendAsync([envelope], Token));

        Assert.True(failure.IsPermanent);
    }

    [Fact]
    public async Task Holds_back_the_rest_of_a_topic_after_a_failed_batch_so_no_later_message_overtakes()
    {
        await using var client = new FakeServiceBusClient(maxMessagesPerBatch: 1);
        var transport = Transport(client);
        await transport.SendAsync([Envelope("payments.payment-succeeded.v1")], Token);
        var sender = client.SendersOf("payments")[0];
        sender.Failures.Enqueue(new ServiceBusException("Gone.", ServiceBusFailureReason.ServiceCommunicationProblem));
        MessageEnvelope[] batch = [.. Enumerable.Range(1, 3).Select(_ => Envelope("payments.payment-succeeded.v1"))];

        var failures = await transport.SendAsync(batch, Token);

        Assert.Equal(batch.Select(envelope => envelope.MessageId), failures.Select(failure => failure.MessageId));
        Assert.Single(sender.Sent);
    }

    [Fact]
    public async Task Sends_to_other_topics_when_one_topic_fails()
    {
        await using var client = new FakeServiceBusClient();
        var transport = Transport(client);
        await transport.SendAsync([Envelope("payments.payment-succeeded.v1")], Token);
        client.SendersOf("payments")[0].Failures.Enqueue(
            new ServiceBusException("Missing.", ServiceBusFailureReason.MessagingEntityNotFound));
        var failing = Envelope("payments.payment-succeeded.v1");

        var failures = await transport.SendAsync([failing, Envelope("orders.order-paid.v1")], Token);

        Assert.Equal(failing.MessageId, Assert.Single(failures).MessageId);
        Assert.Single(client.SentTo("orders"));
    }

    [Fact]
    public async Task Disposes_its_senders()
    {
        await using var client = new FakeServiceBusClient();
        var transport = Transport(client);
        await transport.SendAsync([Envelope("payments.payment-succeeded.v1")], Token);

        await transport.DisposeAsync();

        Assert.True(client.SendersOf("payments")[0].IsDisposed);
    }

    private ServiceBusTransport Transport(ServiceBusClient client)
    {
        var transport = new ServiceBusTransport(client, NullLogger.Instance);
        _transports.Add(transport);
        return transport;
    }

    private static MessageEnvelope Envelope(string type) => new()
    {
        MessageId = Guid.CreateVersion7(),
        Type = type,
        Source = type[..type.IndexOf('.', StringComparison.Ordinal)],
        OccurredAt = DateTimeOffset.UnixEpoch,
        Body = """{"orderId":7}"""u8.ToArray(),
    };
}
