using Moderato.Contracts;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>A module's subscription to <typeparamref name="TEvent"/>, started with
/// <see cref="ModuleMessagingBuilder.On{TEvent}"/>; say what reacts to it. The subscription is named
/// <c>&lt;module&gt;.&lt;message type&gt;</c>; the module needs an <see cref="IInboxStore"/>.</summary>
/// <typeparam name="TEvent">The integration event.</typeparam>
public sealed class IntegrationEventSubscriptionBuilder<TEvent>
    where TEvent : class, IIntegrationEvent<TEvent>
{
    private readonly ModuleMessagingBuilder _module;

    internal IntegrationEventSubscriptionBuilder(ModuleMessagingBuilder module) => _module = module;

    /// <summary><typeparamref name="THandler"/> (registered scoped) handles the event: it translates it into the
    /// module's use case, errors included, and returns a <see cref="MessageOutcome"/>.</summary>
    /// <typeparam name="THandler">The handler.</typeparam>
    /// <returns>The module's builder, to chain.</returns>
    /// <exception cref="InvalidOperationException">The module already subscribes to this event.</exception>
    public ModuleMessagingBuilder HandleWith<THandler>()
        where THandler : class, IIntegrationEventHandler<TEvent> =>
        _module.Subscribe<TEvent, THandler>();

    /// <summary>A timeout (ADR-0041): the event schedules <typeparamref name="TJob"/> at <paramref name="dueAt"/>, one
    /// pending job per <paramref name="correlation"/> (e.g. the order ID), so a redelivery schedules once. The job
    /// stays idempotent: the state may have moved on when it runs.</summary>
    /// <exception cref="ArgumentException">The job's name does not start with the module.</exception>
    /// <exception cref="InvalidOperationException">The module already subscribes to this event.</exception>
    public ModuleMessagingBuilder ScheduleTimeout<TJob, TArgs>(
        Func<TEvent, TArgs> args,
        Func<TEvent, DateTimeOffset> dueAt,
        Func<TEvent, object> correlation)
        where TJob : class, IJob<TArgs>
        where TArgs : notnull
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(dueAt);
        ArgumentNullException.ThrowIfNull(correlation);
        return _module.ScheduleTimeout<TEvent, TJob, TArgs>(
            new TimeoutDefinition<TEvent, TArgs>(TJob.Name, args, dueAt, correlation));
    }
}
