using Moderato.Contracts;

namespace Moderato.Messaging.Abstractions;

/// <summary>
/// The outbox of one module: stages integration events in the caller's unit of work, so they are stored in the same transaction
/// as the aggregate (one <c>SaveChanges</c>) and relayed afterwards, at least once. Resolve it keyed by module name
/// (<c>[FromKeyedServices("banking")] IOutbox outbox</c>); domain event handlers get it passed in.
/// </summary>
public interface IOutbox
{
    /// <summary>
    /// Stages <paramref name="integrationEvent"/>. Its type must be registered with <c>Publishes&lt;TEvent&gt;(messageType)</c>
    /// by this module; otherwise <see cref="InvalidOperationException"/>. Nothing is sent before the caller commits.
    /// </summary>
    /// <typeparam name="TEvent">The integration event type.</typeparam>
    /// <param name="integrationEvent">The event.</param>
    /// <param name="partitionKey">Messages with the same key are delivered in publish order (normally the aggregate ID); <see langword="null"/> = no order.</param>
    void Publish<TEvent>(TEvent integrationEvent, string? partitionKey)
        where TEvent : class, IIntegrationEvent;
}
