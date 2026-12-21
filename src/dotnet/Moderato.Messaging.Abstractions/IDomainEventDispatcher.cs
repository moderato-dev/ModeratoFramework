using Moderato.Domain;

namespace Moderato.Messaging.Abstractions;

/// <summary>
/// Runs the registered <see cref="IDomainEventHandler{TEvent}"/>s for dequeued domain events. Called by the repository
/// before <c>SaveChanges</c>: <c>await dispatcher.DispatchAsync(aggregate.DequeueEvents(), outbox,
/// cancellationToken)</c>.
/// </summary>
public interface IDomainEventDispatcher
{
    /// <summary>
    /// Dispatches the events in order, each to its handlers in registration order. Matching is on the exact event type;
    /// an event without handlers is skipped. The first exception stops the dispatch and propagates.
    /// </summary>
    /// <param name="events">The events, in the order they were raised.</param>
    /// <param name="outbox">The outbox of the module that raised them.</param>
    /// <param name="cancellationToken">Cancels the dispatch.</param>
    /// <returns>A task that completes when every handler ran.</returns>
    ValueTask DispatchAsync(IReadOnlyList<IDomainEvent> events, IOutbox outbox, CancellationToken cancellationToken);
}
