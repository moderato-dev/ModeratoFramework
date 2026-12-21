using Moderato.Contracts;

namespace Moderato.Messaging.Abstractions;

/// <summary>Shortcuts on <see cref="IOutbox"/>.</summary>
public static class OutboxExtensions
{
    /// <summary>
    /// Stages <paramref name="integrationEvent"/> without a partition key: no ordering against other messages.
    /// </summary>
    /// <typeparam name="TEvent">The integration event type.</typeparam>
    /// <param name="outbox">The module's outbox.</param>
    /// <param name="integrationEvent">The event.</param>
    public static void Publish<TEvent>(this IOutbox outbox, TEvent integrationEvent)
        where TEvent : class, IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(integrationEvent, partitionKey: null);
    }
}
