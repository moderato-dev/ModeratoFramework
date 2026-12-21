using Moderato.Domain;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>
/// Runs the domain event handlers (scoped: they resolve from the caller's scope, inside its unit of work).
/// </summary>
internal sealed class DomainEventDispatcher(
    MessagingRegistry registry,
    IServiceProvider scope
) : IDomainEventDispatcher
{
    public async ValueTask DispatchAsync(
        IReadOnlyList<IDomainEvent> events,
        IOutbox outbox,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(outbox);

        foreach (var domainEvent in events)
        {
            foreach (var handler in registry.HandlersFor(domainEvent.GetType()))
            {
                await handler.InvokeAsync(scope, domainEvent, outbox, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
