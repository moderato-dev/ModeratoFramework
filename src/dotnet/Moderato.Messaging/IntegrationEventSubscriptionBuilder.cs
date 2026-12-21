using Moderato.Contracts;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>
/// A module's subscription to <typeparamref name="TEvent"/>, started with
/// <see cref="ModuleMessagingBuilder.On{TEvent}"/>; say what reacts to it. The subscription is named
/// <c>&lt;module&gt;.&lt;message type&gt;</c>; the module needs an <see cref="IInboxStore"/>.
/// </summary>
/// <typeparam name="TEvent">The integration event.</typeparam>
public sealed class IntegrationEventSubscriptionBuilder<TEvent>
    where TEvent : class, IIntegrationEvent<TEvent>
{
    private readonly ModuleMessagingBuilder _module;

    internal IntegrationEventSubscriptionBuilder(ModuleMessagingBuilder module) => _module = module;

    /// <summary>
    /// <typeparamref name="THandler"/> (registered scoped) handles the event: it translates it into the module's use
    /// case, errors included, and returns a <see cref="MessageOutcome"/>.
    /// </summary>
    /// <typeparam name="THandler">The handler.</typeparam>
    /// <returns>The module's builder, to chain.</returns>
    /// <exception cref="InvalidOperationException">The module already subscribes to this event.</exception>
    public ModuleMessagingBuilder HandleWith<THandler>()
        where THandler : class, IIntegrationEventHandler<TEvent> =>
        _module.Subscribe<TEvent, THandler>();

    /// <summary>
    /// A timeout (ADR-0041): the event schedules <typeparamref name="TJob"/> at <paramref name="dueAt"/>, without a
    /// subscriber class. The shared subscriber calls <see cref="IJobScheduler.ScheduleAsync{TArgs}"/> with the
    /// deduplication key <c>&lt;job name&gt;:&lt;correlation&gt;</c> (<c>reservations.expire-hold:42</c>), so a
    /// redelivery schedules once. The job belongs to this module (registered with its <c>AddJobs</c>) and stays
    /// idempotent: the state may have moved on when it runs.
    /// </summary>
    /// <typeparam name="TJob">The job; its <see cref="IJob.Name"/> starts with the module.</typeparam>
    /// <typeparam name="TArgs">The job's arguments (C# infers no type argument once another one is given).</typeparam>
    /// <param name="args">The job's arguments from the event: IDs only.</param>
    /// <param name="dueAt">When the job runs (at once, when in the past).</param>
    /// <param name="correlation">What the timeout is about (the order ID): one pending timeout of this job per
    /// correlation.</param>
    /// <returns>The module's builder, to chain.</returns>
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
