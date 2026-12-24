using System.Diagnostics.CodeAnalysis;
using Moderato.Contracts;

namespace Moderato.Messaging.Abstractions;

/// <summary>Handles an integration event in the consuming module, in a new DI scope with the publisher's context
/// restored. One handler = one <c>SaveChanges</c> of the module (the inbox record commits with it). Must tolerate
/// redelivery (the inbox dedupes) and out-of-order delivery. Register with
/// <c>m.On&lt;TEvent&gt;().HandleWith&lt;THandler&gt;()</c>.</summary>
/// <typeparam name="TEvent">The integration event.</typeparam>
[SuppressMessage(
    "Naming",
    "CA1711:Identifiers should not have incorrect suffix",
    Justification = "Handles integration events, not .NET events; the name pairs with IIntegrationEvent.")]
public interface IIntegrationEventHandler<in TEvent>
    where TEvent : class, IIntegrationEvent
{
    /// <summary>Handles the event. Return <see cref="MessageOutcome.Handled"/>,
    /// <see cref="MessageOutcome.Retry{TError}"/> (run again in a fresh scope) or
    /// <see cref="MessageOutcome.Reject{TError}"/> (dead-letter). An exception is a transient failure: redelivered with
    /// backoff.</summary>
    /// <returns>The outcome; it must not be ignored.</returns>
    Task<MessageOutcome> HandleAsync(
        TEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken);
}
