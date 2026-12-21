using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Domain;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>A subscription with its typed closures: deserialise and call the handler without reflection.</summary>
internal abstract class SubscriptionEntry(
    MessageSubscription descriptor
)
{
    public MessageSubscription Descriptor { get; } = descriptor;

    /// <summary>The name of the job a timeout schedules; otherwise <see langword="null"/>.</summary>
    public virtual string? TimeoutJobName => null;

    public abstract object? Deserialize(ReadOnlyMemory<byte> body, JsonSerializerOptions options);

    public abstract Task<MessageOutcome> InvokeAsync(
        IServiceProvider scope,
        object message,
        MessageContext context,
        CancellationToken cancellationToken);
}

internal sealed class SubscriptionEntry<TEvent, THandler>(
    MessageSubscription descriptor
) : SubscriptionEntry(descriptor)
    where TEvent : class, IIntegrationEvent
    where THandler : class, IIntegrationEventHandler<TEvent>
{
    public override object? Deserialize(ReadOnlyMemory<byte> body, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize<TEvent>(body.Span, options);

    public override Task<MessageOutcome> InvokeAsync(
        IServiceProvider scope,
        object message,
        MessageContext context,
        CancellationToken cancellationToken) =>
        scope.GetRequiredService<THandler>().HandleAsync((TEvent)message, context, cancellationToken);
}

/// <summary>A domain event handler with its typed closure.</summary>
internal abstract class DomainEventHandlerEntry(
    DomainEventHandlerRegistration descriptor
)
{
    public DomainEventHandlerRegistration Descriptor { get; } = descriptor;

    public abstract ValueTask InvokeAsync(
        IServiceProvider scope,
        IDomainEvent domainEvent,
        IOutbox outbox,
        CancellationToken cancellationToken);
}

internal sealed class DomainEventHandlerEntry<TEvent, THandler>(
    DomainEventHandlerRegistration descriptor
) : DomainEventHandlerEntry(descriptor)
    where TEvent : IDomainEvent
    where THandler : class, IDomainEventHandler<TEvent>
{
    public override ValueTask InvokeAsync(
        IServiceProvider scope,
        IDomainEvent domainEvent,
        IOutbox outbox,
        CancellationToken cancellationToken) =>
        scope.GetRequiredService<THandler>().HandleAsync((TEvent)domainEvent, outbox, cancellationToken);
}

/// <summary>What one module registered; a singleton per module, combined by <see cref="MessagingRegistry"/>.</summary>
internal sealed class ModuleMessagingRegistration(
    string module
)
{
    private readonly List<Type> _unfinishedSubscriptions = [];

    public string Module { get; } = module;

    public List<MessagePublication> Publications { get; } = [];

    public List<SubscriptionEntry> Subscriptions { get; } = [];

    public List<DomainEventHandlerEntry> DomainEventHandlers { get; } = [];

    private bool _isSealed;

    public void StartSubscription(Type eventType)
    {
        ThrowIfSealed();
        _unfinishedSubscriptions.Add(eventType);
    }

    /// <summary>
    /// After <c>AddMessaging</c> returns: a builder kept and used later would register nothing the registry ever reads.
    /// </summary>
    public void Seal() => _isSealed = true;

    /// <summary>
    /// Throws when <c>On&lt;T&gt;()</c> was called without <c>HandleWith</c>: nothing would react to the event.
    /// </summary>
    public void ThrowIfSubscriptionUnfinished()
    {
        if (_unfinishedSubscriptions.Count > 0)
        {
            throw new InvalidOperationException(
                $"Module '{Module}' starts a subscription to "
                + $"{string.Join(", ", _unfinishedSubscriptions.Select(type => type.Name))} without a handler: finish "
                    + "it with m.On<TEvent>().HandleWith<THandler>().");
        }
    }

    public void Add(MessagePublication publication)
    {
        ThrowIfSealed();
        foreach (var existing in Publications)
        {
            if (existing.EventType == publication.EventType || existing.MessageType == publication.MessageType)
            {
                throw new InvalidOperationException(
                    $"Module '{Module}' publishes {publication.EventType.Name} as '{publication.MessageType}', but "
                    + $"already registered {existing.EventType.Name} as '{existing.MessageType}': one wire name per "
                        + "event type.");
            }
        }

        Publications.Add(publication);
    }

    public void Add(SubscriptionEntry subscription)
    {
        ThrowIfSealed();
        _unfinishedSubscriptions.Remove(subscription.Descriptor.EventType);
        if (Subscriptions.Exists(existing => existing.Descriptor.Name == subscription.Descriptor.Name))
        {
            throw new InvalidOperationException(
                $"Module '{Module}' subscribes to '{subscription.Descriptor.MessageType}' twice: one handler per "
                + "module and message type.");
        }

        Subscriptions.Add(subscription);
    }

    public void Add(DomainEventHandlerEntry handler)
    {
        ThrowIfSealed();
        if (DomainEventHandlers.Exists(existing => existing.Descriptor == handler.Descriptor))
        {
            throw new InvalidOperationException(
                $"Module '{Module}' registers {handler.Descriptor.HandlerType.Name} for "
                + $"{handler.Descriptor.EventType.Name} twice.");
        }

        DomainEventHandlers.Add(handler);
    }

    private void ThrowIfSealed()
    {
        if (_isSealed)
        {
            throw new InvalidOperationException(
                $"Messaging of module '{Module}' is complete: register publications, subscriptions and handlers inside "
                + $"services.AddMessaging(\"{Module}\", m => ...), not after services.AddMessaging returned.");
        }
    }
}
