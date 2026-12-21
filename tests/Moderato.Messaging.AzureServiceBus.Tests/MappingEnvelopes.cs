using Azure.Messaging.ServiceBus;
using Moderato.Context;

namespace Moderato.Messaging.AzureServiceBus.Tests;

public sealed class MappingEnvelopes
{
    private const string TraceParent = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01";

    private static readonly MessageEnvelope Envelope = new()
    {
        MessageId = Guid.CreateVersion7(),
        Type = "payments.payment-succeeded.v1",
        Source = "payments",
        OccurredAt = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero).AddTicks(1234567),
        Body = """{"orderId":7}"""u8.ToArray(),
        Headers = new Dictionary<string, string>
        {
            [ContextHeaders.TraceParent] = TraceParent,
            [ContextHeaders.UserId] = "user-42"
        },
        PartitionKey = "order-7",
    };

    [Fact]
    public void Sends_the_id_for_duplicate_detection_the_type_as_subject_and_the_body_as_json_bytes()
    {
        var message = ServiceBusEnvelopes.ToMessage(Envelope);

        Assert.Equal(Envelope.MessageId.ToString(), message.MessageId);
        Assert.Equal(Envelope.Type, message.Subject);
        Assert.Equal("application/json", message.ContentType);
        Assert.Equal(Envelope.Body.ToArray(), message.Body.ToArray());
    }

    [Fact]
    public void Sends_source_time_and_headers_as_application_properties()
    {
        var properties = ServiceBusEnvelopes.ToMessage(Envelope).ApplicationProperties;

        Assert.Equal("payments", properties["cloudEvents:source"]);
        Assert.Equal("2026-12-10T09:00:00.1234567+00:00", properties["cloudEvents:time"]);
        Assert.Equal("user-42", properties[ContextHeaders.UserId]);
        Assert.Equal(TraceParent, properties[ContextHeaders.TraceParent]);
    }

    [Fact]
    public void Uses_the_partition_key_as_session_so_the_messages_of_one_key_are_handled_in_order()
    {
        var message = ServiceBusEnvelopes.ToMessage(Envelope);

        Assert.Equal("order-7", message.SessionId);
        Assert.Equal("order-7", message.ApplicationProperties["cloudEvents:partitionkey"]);
    }

    [Fact]
    public void Gives_a_message_without_partition_key_a_session_of_its_own()
    {
        var message = ServiceBusEnvelopes.ToMessage(Envelope with { PartitionKey = null });

        Assert.Equal(Envelope.MessageId.ToString(), message.SessionId);
        Assert.False(message.ApplicationProperties.ContainsKey("cloudEvents:partitionkey"));
    }

    [Fact]
    public void Shortens_a_partition_key_longer_than_a_session_id_may_be()
    {
        var key = new string('k', 200);

        var message = ServiceBusEnvelopes.ToMessage(Envelope with { PartitionKey = key });

        Assert.Equal(ServiceBusNames.Fit(key, ServiceBusNames.MaxSessionIdLength), message.SessionId);
        Assert.Equal(key, message.ApplicationProperties["cloudEvents:partitionkey"]);
    }

    [Fact]
    public void Sets_the_diagnostic_id_to_the_publishers_traceparent_so_the_brokers_own_spans_join_that_trace()
    {
        var message = ServiceBusEnvelopes.ToMessage(Envelope);

        Assert.Equal(TraceParent, message.ApplicationProperties["Diagnostic-Id"]);
    }

    [Fact]
    public void Reads_back_the_envelope_it_sent()
    {
        var received = Received(ServiceBusEnvelopes.ToMessage(Envelope));

        Assert.True(ServiceBusEnvelopes.TryRead(received, out var envelope, out var error), error);
        Assert.Equal(
            (Envelope.MessageId, Envelope.Type, Envelope.Source, Envelope.OccurredAt, Envelope.PartitionKey),
            (envelope.MessageId, envelope.Type, envelope.Source, envelope.OccurredAt, envelope.PartitionKey));
        Assert.Equal(Envelope.Body.ToArray(), envelope.Body.ToArray());
        Assert.Equal(Envelope.Headers.OrderBy(header => header.Key), envelope.Headers.OrderBy(header => header.Key));
    }

    [Fact]
    public void Reads_no_partition_key_from_a_message_that_had_none()
    {
        var received = Received(ServiceBusEnvelopes.ToMessage(Envelope with { PartitionKey = null }));

        Assert.True(ServiceBusEnvelopes.TryRead(received, out var envelope, out _));
        Assert.Null(envelope.PartitionKey);
    }

    [Fact]
    public void Leaves_the_brokers_diagnostic_id_out_of_the_headers_so_the_trace_is_restored_once()
    {
        var sent = ServiceBusEnvelopes.ToMessage(Envelope with { Headers = new Dictionary<string, string>() });
        sent.ApplicationProperties["Diagnostic-Id"] = TraceParent;

        Assert.True(ServiceBusEnvelopes.TryRead(Received(sent), out var envelope, out _));
        Assert.Empty(envelope.Headers);
    }

    [Theory]
    [InlineData("not-a-guid", "payments.payment-succeeded.v1", "cloudEvents:source", "MessageId")]
    [InlineData(null, "", "cloudEvents:source", "Subject")]
    [InlineData(null, "payments.payment-succeeded.v1", "other", "cloudEvents:source")]
    public void Refuses_a_message_that_is_not_an_envelope_and_says_why(
        string? messageId,
        string subject,
        string sourceProperty,
        string reason)
    {
        var message = new ServiceBusMessage("{}")
        {
            MessageId = messageId ?? Guid.NewGuid().ToString(),
            Subject = subject
        };
        message.ApplicationProperties[sourceProperty] = "payments";
        message.ApplicationProperties["cloudEvents:time"] = "2026-12-10T09:00:00+00:00";

        Assert.False(ServiceBusEnvelopes.TryRead(Received(message), out _, out var error));
        Assert.Contains(reason, error, StringComparison.Ordinal);
    }

    private static ServiceBusReceivedMessage Received(ServiceBusMessage sent) =>
        ServiceBusModelFactory.ServiceBusReceivedMessage(
            body: sent.Body,
            messageId: sent.MessageId,
            sessionId: sent.SessionId,
            subject: sent.Subject,
            contentType: sent.ContentType,
            properties: sent.ApplicationProperties,
            deliveryCount: 1);
}
