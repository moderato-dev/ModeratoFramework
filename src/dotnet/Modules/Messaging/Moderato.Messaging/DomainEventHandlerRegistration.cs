using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>A domain event handler of a module (<c>m.Handles&lt;TEvent, THandler&gt;()</c>).</summary>
/// <param name="Module">The module.</param>
/// <param name="EventType">The domain event.</param>
/// <param name="HandlerType">The <see cref="IDomainEventHandler{TEvent}"/>.</param>
public sealed record DomainEventHandlerRegistration(string Module, Type EventType, Type HandlerType);
