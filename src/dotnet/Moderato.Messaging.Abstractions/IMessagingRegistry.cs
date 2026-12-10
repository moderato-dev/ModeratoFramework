namespace Moderato.Messaging.Abstractions;

/// <summary>
/// Everything the modules registered explicitly with <c>services.AddMessaging(module, ...)</c>: publications, subscriptions and
/// domain event handlers. Read by transports (topology), AsyncAPI generation and convention tests; nothing is scanned.
/// </summary>
public interface IMessagingRegistry
{
    /// <summary>The modules that registered messaging, in registration order.</summary>
    IReadOnlyList<string> Modules { get; }

    /// <summary>Every published integration event: one per wire name, one wire name per CLR type.</summary>
    IReadOnlyList<MessagePublication> Publications { get; }

    /// <summary>Every subscription: one per consuming module and wire name.</summary>
    IReadOnlyList<MessageSubscription> Subscriptions { get; }

    /// <summary>Every domain event handler.</summary>
    IReadOnlyList<DomainEventHandlerRegistration> DomainEventHandlers { get; }

    /// <summary>The subscriptions that take <paramref name="messageType"/>, in registration order.</summary>
    /// <param name="messageType">The wire name.</param>
    /// <returns>The subscriptions; empty when nobody subscribes.</returns>
    IReadOnlyList<MessageSubscription> SubscriptionsFor(string messageType);
}
