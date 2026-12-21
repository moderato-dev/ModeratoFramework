using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Contracts;
using Moderato.Domain;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>
/// Registers what one module publishes, consumes and translates; from
/// <see cref="MessagingServiceCollectionExtensions.AddMessaging"/>.
/// </summary>
public sealed class ModuleMessagingBuilder
{
    private readonly ModuleMessagingRegistration _registration;

    internal ModuleMessagingBuilder(IServiceCollection services, ModuleMessagingRegistration registration)
    {
        Services = services;
        _registration = registration;
    }

    /// <summary>
    /// The module name (<c>IModule.Name</c>): the envelope source and the key of the module's outbox and inbox stores.
    /// </summary>
    public string Module => _registration.Module;

    /// <summary>The host's services, for store adapters (<c>m.UseInMemoryStores()</c>, the EF Core outbox).</summary>
    public IServiceCollection Services { get; }

    /// <summary>
    /// The module publishes <typeparamref name="TEvent"/> under its wire name
    /// (<see cref="IIntegrationEvent{TSelf}.MessageType"/>).
    /// </summary>
    /// <typeparam name="TEvent">The integration event, in the module's <c>Application.Contracts</c>.</typeparam>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentException">The wire name breaks <see cref="MessageTypeName.Pattern"/> or does not start
    /// with the module.</exception>
    /// <exception cref="InvalidOperationException">The event type or its wire name is already published by this
    /// module.</exception>
    public ModuleMessagingBuilder Publishes<TEvent>()
        where TEvent : class, IIntegrationEvent<TEvent> =>
        PublishesAs<TEvent>(TEvent.MessageType);

    /// <summary>
    /// Framework message families only: publishes an event whose wire name depends on the module
    /// (<c>&lt;module&gt;.audit-recorded.v1</c>, ADR-0004). Application events carry their name: use
    /// <see cref="Publishes{TEvent}"/>.
    /// </summary>
    /// <typeparam name="TEvent">The family's event type.</typeparam>
    /// <param name="messageType">The module's wire name of the family.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentException">The name breaks <see cref="MessageTypeName.Pattern"/> or does not start with
    /// the module.</exception>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public ModuleMessagingBuilder PublishesAs<TEvent>(string messageType)
        where TEvent : class, IIntegrationEvent
    {
        MessageTypeName.ThrowIfInvalid(messageType, typeof(TEvent));
        if (!messageType.StartsWith(Module + ".", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Module '{Module}' can only publish message types that start with '{Module}.', not "
                + $"{typeof(TEvent).Name} as '{messageType}'.");
        }

        _registration.Add(new MessagePublication(Module, messageType, typeof(TEvent)));
        return this;
    }

    /// <summary>
    /// Starts the module's subscription to <typeparamref name="TEvent"/> (its wire name:
    /// <see cref="IIntegrationEvent{TSelf}.MessageType"/>); finish it with
    /// <see cref="IntegrationEventSubscriptionBuilder{TEvent}.HandleWith{THandler}"/>:
    /// <c>m.On&lt;PaymentSucceededIntegrationEvent&gt;().HandleWith&lt;MarkOrderPaid&gt;()</c>. One subscription per
    /// module and event.
    /// </summary>
    /// <typeparam name="TEvent">The integration event, from the publisher's contracts.</typeparam>
    /// <returns>The subscription to finish.</returns>
    /// <exception cref="ArgumentException">The wire name breaks <see cref="MessageTypeName.Pattern"/>.</exception>
    public IntegrationEventSubscriptionBuilder<TEvent> On<TEvent>()
        where TEvent : class, IIntegrationEvent<TEvent>
    {
        MessageTypeName.ThrowIfInvalid(TEvent.MessageType, typeof(TEvent));
        _registration.StartSubscription(typeof(TEvent));
        return new IntegrationEventSubscriptionBuilder<TEvent>(this);
    }

    internal ModuleMessagingBuilder Subscribe<TEvent, THandler>()
        where TEvent : class, IIntegrationEvent<TEvent>
        where THandler : class, IIntegrationEventHandler<TEvent> =>
        SubscribesAs<TEvent, THandler>(TEvent.MessageType);

    internal ModuleMessagingBuilder ScheduleTimeout<TEvent, TJob, TArgs>(TimeoutDefinition<TEvent, TArgs> timeout)
        where TEvent : class, IIntegrationEvent<TEvent>
        where TJob : class, IJob<TArgs>
        where TArgs : notnull
    {
        if (!timeout.JobName.StartsWith(Module + ".", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Module '{Module}' schedules only its own jobs as timeouts (names starting with '{Module}.'), not "
                + $"{typeof(TJob).Name} ('{timeout.JobName}').");
        }

        var subscription = new MessageSubscription(
            $"{Module}.{TEvent.MessageType}",
            Module,
            TEvent.MessageType,
            typeof(TEvent),
            typeof(TimeoutScheduler<TEvent, TArgs>))
        {
            TimeoutJob = typeof(TJob),
        };
        _registration.Add(new TimeoutSubscriptionEntry<TEvent, TArgs>(subscription, timeout));
        return this;
    }

    /// <summary>
    /// Framework message families only: subscribes to a module-dependent wire name (<see cref="PublishesAs{TEvent}"/>).
    /// Application subscriptions use <see cref="On{TEvent}"/>.
    /// </summary>
    /// <typeparam name="TEvent">The family's event type.</typeparam>
    /// <typeparam name="THandler">The handler.</typeparam>
    /// <param name="messageType">The publisher's wire name of the family.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentException">The name breaks <see cref="MessageTypeName.Pattern"/>.</exception>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public ModuleMessagingBuilder SubscribesAs<TEvent, THandler>(string messageType)
        where TEvent : class, IIntegrationEvent
        where THandler : class, IIntegrationEventHandler<TEvent>
    {
        MessageTypeName.ThrowIfInvalid(messageType, typeof(TEvent));
        var subscription = new MessageSubscription(
            $"{Module}.{messageType}",
            Module,
            messageType,
            typeof(TEvent),
            typeof(THandler));
        _registration.Add(new SubscriptionEntry<TEvent, THandler>(subscription));
        Services.TryAddScoped<THandler>();
        return this;
    }

    /// <summary>
    /// <typeparamref name="THandler"/> (registered scoped) handles the module's domain event
    /// <typeparamref name="TEvent"/>, in the transaction that raised it. Handlers of one event run in registration
    /// order.
    /// </summary>
    /// <typeparam name="TEvent">The domain event.</typeparam>
    /// <typeparam name="THandler">The handler.</typeparam>
    /// <returns>The same builder.</returns>
    /// <exception cref="InvalidOperationException">The same handler is registered for the event twice.</exception>
    public ModuleMessagingBuilder Handles<TEvent, THandler>()
        where TEvent : IDomainEvent
        where THandler : class, IDomainEventHandler<TEvent>
    {
        _registration.Add(
            new DomainEventHandlerEntry<TEvent, THandler>(
                new DomainEventHandlerRegistration(Module, typeof(TEvent), typeof(THandler))));
        Services.TryAddScoped<THandler>();
        return this;
    }
}
