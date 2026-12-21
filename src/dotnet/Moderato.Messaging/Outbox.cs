using System.Text.Json;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>
/// The <see cref="IOutbox"/> of one module (keyed scoped): builds the envelope and appends it to the module's store.
/// </summary>
internal sealed class Outbox(
    string module,
    MessagingRegistry registry,
    MessageSerializer serializer,
    IOutboxStore store,
    IContextPropagator propagator,
    TimeProvider time
) : IOutbox
{
    public void Publish<TEvent>(TEvent integrationEvent, string? partitionKey)
        where TEvent : class, IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        if (!registry.TryGetPublication(typeof(TEvent), out var publication) || publication.Module != module)
        {
            var publisher = publication is null ? "no module" : $"module '{publication.Module}'";
            throw new InvalidOperationException(
                $"Module '{module}' does not publish {typeof(TEvent).Name} ({publisher} does): register it with "
                + $"m.Publishes<{typeof(TEvent).Name}>() in services.AddMessaging(\"{module}\", ...).");
        }

        var now = time.GetUtcNow();
        var messageId = Guid.CreateVersion7(now);

        // Captured inside the publish activity: the stored traceparent is this span, the parent of the consumer's.
        using var activity = MessagingActivities.StartPublish(module, publication.MessageType, messageId);
        store.Append(new MessageEnvelope
        {
            MessageId = messageId,
            Type = publication.MessageType,
            Source = module,
            OccurredAt = now,
            Body = JsonSerializer.SerializeToUtf8Bytes(integrationEvent, serializer.Options),
            Headers = propagator.Capture(),
            PartitionKey = partitionKey,
        });
    }
}
