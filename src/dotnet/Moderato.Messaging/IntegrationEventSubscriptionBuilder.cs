using Moderato.Contracts;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>
/// A module's subscription to <typeparamref name="TEvent"/>, started with <see cref="ModuleMessagingBuilder.On{TEvent}"/>; say what reacts to it.
/// The subscription is named <c>&lt;module&gt;.&lt;message type&gt;</c>; the module needs an <see cref="IInboxStore"/>.
/// </summary>
/// <typeparam name="TEvent">The integration event.</typeparam>
public sealed class IntegrationEventSubscriptionBuilder<TEvent>
    where TEvent : class, IIntegrationEvent<TEvent>
{
    private readonly ModuleMessagingBuilder _module;

    internal IntegrationEventSubscriptionBuilder(ModuleMessagingBuilder module) => _module = module;

    /// <summary>
    /// <typeparamref name="THandler"/> (registered scoped) handles the event: it translates it into the module's use case, errors included,
    /// and returns a <see cref="MessageOutcome"/>.
    /// </summary>
    /// <typeparam name="THandler">The handler.</typeparam>
    /// <returns>The module's builder, to chain.</returns>
    /// <exception cref="InvalidOperationException">The module already subscribes to this event.</exception>
    public ModuleMessagingBuilder HandleWith<THandler>()
        where THandler : class, IIntegrationEventHandler<TEvent> =>
        _module.Subscribe<TEvent, THandler>();
}
