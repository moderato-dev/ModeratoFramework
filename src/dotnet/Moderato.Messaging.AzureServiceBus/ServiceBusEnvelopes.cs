using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Azure.Messaging.ServiceBus;
using Moderato.Context;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>
/// Envelope ↔ Service Bus message. Broker fields: <c>MessageId</c> (duplicate detection, inbox key), <c>Subject</c> =
/// type (the subscription filter), <c>SessionId</c> = partition key (ordering), JSON body as is. CloudEvents AMQP names
/// for source, time and partition key; the context headers as they are.
/// </summary>
internal static class ServiceBusEnvelopes
{
    public const string SourceProperty = "cloudEvents:source";
    public const string TimeProperty = "cloudEvents:time";
    public const string PartitionKeyProperty = "cloudEvents:partitionkey";

    /// <summary>
    /// The SDK's own trace property; it starts no activity of its own when the message already carries one.
    /// </summary>
    public const string DiagnosticIdProperty = "Diagnostic-Id";

    public const string JsonContentType = "application/json";

    public static ServiceBusMessage ToMessage(MessageEnvelope envelope)
    {
        var message = new ServiceBusMessage(BinaryData.FromBytes(envelope.Body))
        {
            MessageId = envelope.MessageId.ToString(),
            Subject = envelope.Type,
            ContentType = JsonContentType,

            // Every subscription requires sessions; a message without key is a session of its own (released after one
            // message).
            SessionId = envelope.PartitionKey is { } key
                ? ServiceBusNames.Fit(key, ServiceBusNames.MaxSessionIdLength)
                : envelope.MessageId.ToString(),
        };
        foreach (var (name, value) in envelope.Headers)
        {
            if (!IsReserved(name))
            {
                message.ApplicationProperties[name] = value;
            }
        }

        message.ApplicationProperties[SourceProperty] = envelope.Source;
        message.ApplicationProperties[TimeProperty] = envelope.OccurredAt.ToString("O", CultureInfo.InvariantCulture);
        if (envelope.PartitionKey is not null)
        {
            message.ApplicationProperties[PartitionKeyProperty] = envelope.PartitionKey;
        }

        // The publisher's trace, not the relay's: the SDK's spans (when enabled) then join the same trace as
        // Moderato's.
        if (envelope.Headers.TryGetValue(ContextHeaders.TraceParent, out var traceParent))
        {
            message.ApplicationProperties[DiagnosticIdProperty] = traceParent;
        }

        return message;
    }

    public static bool TryRead(
        ServiceBusReceivedMessage message,
        [NotNullWhen(true)] out MessageEnvelope? envelope,
        [NotNullWhen(false)] out string? error)
    {
        envelope = null;
        var properties = message.ApplicationProperties;
        if (!Guid.TryParse(message.MessageId, out var messageId))
        {
            error = $"MessageId '{message.MessageId}' is not a GUID.";
            return false;
        }

        if (string.IsNullOrEmpty(message.Subject))
        {
            error = "Subject (the message type) is empty.";
            return false;
        }

        if (properties.GetValueOrDefault(SourceProperty) is not string { Length: > 0 } source)
        {
            error = $"Application property {SourceProperty} is missing.";
            return false;
        }

        if (properties.GetValueOrDefault(TimeProperty) is not string time
            || !DateTimeOffset.TryParseExact(
                time,
                "O",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var occurredAt))
        {
            error = $"Application property {TimeProperty} is missing or not an ISO 8601 time.";
            return false;
        }

        var headers = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in properties)
        {
            if (!IsReserved(name) && value is string text)
            {
                headers[name] = text;
            }
        }

        envelope = new MessageEnvelope
        {
            MessageId = messageId,
            Type = message.Subject,
            Source = source,
            OccurredAt = occurredAt,
            Body = message.Body.ToMemory(),
            Headers = headers,
            PartitionKey = properties.GetValueOrDefault(PartitionKeyProperty) as string,
        };
        error = null;
        return true;
    }

    private static bool IsReserved(string name) =>
        name.StartsWith("cloudEvents:", StringComparison.Ordinal) || string.Equals(
            name,
            DiagnosticIdProperty,
            StringComparison.OrdinalIgnoreCase);
}
