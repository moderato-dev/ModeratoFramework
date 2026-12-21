using System.Diagnostics.CodeAnalysis;
using Moderato.Domain;

namespace Moderato.Messaging.Abstractions;

/// <summary>
/// Reacts to a domain event of its own module, inside the transaction that raised it (before <c>SaveChanges</c>).
/// Only translates: publish integration events on the outbox or add audit meaning; never change another aggregate.
/// Register with <c>m.Handles&lt;TEvent, THandler&gt;()</c>.
/// </summary>
/// <typeparam name="TEvent">The domain event.</typeparam>
[SuppressMessage(
    "Naming",
    "CA1711:Identifiers should not have incorrect suffix",
    Justification = "Handles domain events, not .NET events; the name pairs with IDomainEvent.")]
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    /// <summary>Handles the event. An exception fails the save: nothing is committed.</summary>
    /// <param name="domainEvent">The event.</param>
    /// <param name="outbox">The outbox of the module, in the same unit of work.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the event is handled.</returns>
    ValueTask HandleAsync(TEvent domainEvent, IOutbox outbox, CancellationToken cancellationToken);
}
