using Moderato.Contracts;

namespace Moderato.Messaging.Abstractions;

/// <summary>
/// The outbox of one module: stages integration events in the caller's unit of work, so they are stored in the same
/// transaction as the aggregate (one <c>SaveChanges</c>) and relayed afterwards, at least once. Resolve it keyed by
/// module name (<c>[FromKeyedServices("banking")] IOutbox outbox</c>); domain event handlers get it passed in.
/// </summary>
public interface IOutbox
{
    /// <summary>Stages <paramref name="integrationEvent"/>. Its type must be registered with
    /// <c>m.Publishes&lt;TEvent&gt;()</c> by this module; otherwise <see cref="InvalidOperationException"/>. Nothing is
    /// sent before the caller commits.</summary>
    void Publish<TEvent>(TEvent integrationEvent, string? partitionKey)
        where TEvent : class, IIntegrationEvent;
}
