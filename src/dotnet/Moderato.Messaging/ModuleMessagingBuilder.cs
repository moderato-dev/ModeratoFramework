using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Contracts;
using Moderato.Domain;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>Registers what one module publishes, consumes and translates; from <see cref="MessagingServiceCollectionExtensions.AddMessaging"/>.</summary>
public sealed class ModuleMessagingBuilder
{
    private readonly ModuleMessagingRegistration _registration;

    internal ModuleMessagingBuilder(IServiceCollection services, ModuleMessagingRegistration registration)
    {
        Services = services;
        _registration = registration;
    }

    /// <summary>The module name (<c>IModule.Name</c>): the envelope source and the key of the module's outbox and inbox stores.</summary>
    public string Module => _registration.Module;

    /// <summary>The host's services, for store adapters (<c>m.UseInMemoryStores()</c>, the EF Core outbox).</summary>
    public IServiceCollection Services { get; }

    /// <summary>The module publishes <typeparamref name="TEvent"/> under <paramref name="messageType"/>.</summary>
    /// <typeparam name="TEvent">The integration event, in the module's <c>Application.Contracts</c>.</typeparam>
    /// <param name="messageType">The stable wire name, starting with the module name (<c>orders.order-paid.v1</c>); see <see cref="MessageTypeName"/>.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentException">The name breaks <see cref="MessageTypeName.Pattern"/> or does not start with the module.</exception>
    /// <exception cref="InvalidOperationException">The event type or the name is already published by this module.</exception>
    public ModuleMessagingBuilder Publishes<TEvent>(string messageType)
        where TEvent : class, IIntegrationEvent
    {
        MessageTypeName.ThrowIfInvalid(messageType, nameof(messageType));
        if (!messageType.StartsWith(Module + ".", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Module '{Module}' can only publish message types that start with '{Module}.', not '{messageType}'.", nameof(messageType));
        }

        _registration.Add(new MessagePublication(Module, messageType, typeof(TEvent)));
        return this;
    }

    /// <summary>
    /// The module consumes <paramref name="messageType"/> with <typeparamref name="THandler"/> (registered scoped). The subscription is named
    /// <c>&lt;module&gt;.&lt;messageType&gt;</c>; the module needs an <see cref="IInboxStore"/>.
    /// </summary>
    /// <typeparam name="TEvent">The integration event, from the publisher's contracts.</typeparam>
    /// <typeparam name="THandler">The handler.</typeparam>
    /// <param name="messageType">The publisher's wire name.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="InvalidOperationException">The module already subscribes to this message type.</exception>
    public ModuleMessagingBuilder Subscribes<TEvent, THandler>(string messageType)
        where TEvent : class, IIntegrationEvent
        where THandler : class, IIntegrationEventHandler<TEvent>
    {
        MessageTypeName.ThrowIfInvalid(messageType, nameof(messageType));
        var subscription = new MessageSubscription($"{Module}.{messageType}", Module, messageType, typeof(TEvent), typeof(THandler));
        _registration.Add(new SubscriptionEntry<TEvent, THandler>(subscription));
        Services.TryAddScoped<THandler>();
        return this;
    }

    /// <summary>
    /// <typeparamref name="THandler"/> (registered scoped) handles the module's domain event <typeparamref name="TEvent"/>, in the
    /// transaction that raised it. Handlers of one event run in registration order.
    /// </summary>
    /// <typeparam name="TEvent">The domain event.</typeparam>
    /// <typeparam name="THandler">The handler.</typeparam>
    /// <returns>The same builder.</returns>
    /// <exception cref="InvalidOperationException">The same handler is registered for the event twice.</exception>
    public ModuleMessagingBuilder Handles<TEvent, THandler>()
        where TEvent : IDomainEvent
        where THandler : class, IDomainEventHandler<TEvent>
    {
        _registration.Add(new DomainEventHandlerEntry<TEvent, THandler>(new DomainEventHandlerRegistration(Module, typeof(TEvent), typeof(THandler))));
        Services.TryAddScoped<THandler>();
        return this;
    }
}
