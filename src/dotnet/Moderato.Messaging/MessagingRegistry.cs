using System.Diagnostics.CodeAnalysis;

namespace Moderato.Messaging;

/// <summary>
/// Combines the module registrations and checks the rules that span modules; built once, read lock-free.
/// </summary>
internal sealed class MessagingRegistry : IMessagingRegistry
{
    private readonly Dictionary<Type, MessagePublication> _publicationsByEvent = [];
    private readonly Dictionary<string, SubscriptionEntry> _subscriptionsByName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MessageSubscription[]> _subscriptionsByType;
    private readonly Dictionary<Type, DomainEventHandlerEntry[]> _domainHandlersByEvent;

    public MessagingRegistry(IEnumerable<ModuleMessagingRegistration> registrations)
    {
        var modules = registrations.ToList();
        Modules = [.. modules.Select(module => module.Module)];
        Publications = [.. modules.SelectMany(module => module.Publications)];
        Subscriptions = [.. modules.SelectMany(module => module.Subscriptions).Select(entry => entry.Descriptor)];
        DomainEventHandlers = [
            .. modules.SelectMany(module => module.DomainEventHandlers).Select(entry => entry.Descriptor)
        ];

        var byMessageType = new Dictionary<string, MessagePublication>(StringComparer.Ordinal);
        foreach (var publication in Publications)
        {
            if (_publicationsByEvent.TryGetValue(publication.EventType, out var other) || byMessageType.TryGetValue(
                publication.MessageType,
                out other))
            {
                throw new InvalidOperationException(
                    $"{publication.EventType.Name} as '{publication.MessageType}' (module '{publication.Module}') "
                    + $"clashes with {other.EventType.Name} as '{other.MessageType}' (module '{other.Module}'): one "
                        + "publisher per event type and per message type.");
            }

            _publicationsByEvent.Add(publication.EventType, publication);
            byMessageType.Add(publication.MessageType, publication);
        }

        foreach (var entry in modules.SelectMany(module => module.Subscriptions))
        {
            _subscriptionsByName.Add(entry.Descriptor.Name, entry);
        }

        _subscriptionsByType = Subscriptions.GroupBy(s => s.MessageType, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);

        var handlers = modules.SelectMany(module => module.DomainEventHandlers).ToList();
        foreach (var group in handlers.GroupBy(handler => handler.Descriptor.EventType))
        {
            var owners = group.Select(handler => handler.Descriptor.Module).Distinct(StringComparer.Ordinal).ToList();
            if (owners.Count > 1)
            {
                throw new InvalidOperationException(
                    $"{group.Key.Name} is handled by modules {string.Join(", ", owners)}: a domain event stays in its "
                    + "module; publish an integration event instead.");
            }
        }

        _domainHandlersByEvent = handlers.GroupBy(handler => handler.Descriptor.EventType).ToDictionary(
            group => group.Key,
            group => group.ToArray());
        PublishingModules = [.. Modules.Where(module => Publications.Any(p => p.Module == module))];
        SubscribingModules = [.. Modules.Where(module => Subscriptions.Any(s => s.Module == module))];
    }

    public IReadOnlyList<string> Modules { get; }

    public IReadOnlyList<MessagePublication> Publications { get; }

    public IReadOnlyList<MessageSubscription> Subscriptions { get; }

    /// <summary>The timeout subscriptions with the name of the job each schedules.</summary>
    public IEnumerable<(MessageSubscription Subscription, string JobName)> Timeouts =>
        _subscriptionsByName.Values.Where(entry => entry.TimeoutJobName is not null).Select(
            entry => (entry.Descriptor, entry.TimeoutJobName!));

    public IReadOnlyList<DomainEventHandlerRegistration> DomainEventHandlers { get; }

    /// <summary>Modules with an outbox to relay.</summary>
    public IReadOnlyList<string> PublishingModules { get; }

    /// <summary>Modules that need an inbox.</summary>
    public IReadOnlyList<string> SubscribingModules { get; }

    public IReadOnlyList<MessageSubscription> SubscriptionsFor(string messageType) =>
        _subscriptionsByType.TryGetValue(messageType, out var subscriptions) ? subscriptions : [];

    public bool TryGetPublication(Type eventType, [NotNullWhen(true)] out MessagePublication? publication) =>
        _publicationsByEvent.TryGetValue(eventType, out publication);

    public bool TryGetSubscription(string name, [NotNullWhen(true)] out SubscriptionEntry? subscription) =>
        _subscriptionsByName.TryGetValue(name, out subscription);

    public IReadOnlyList<DomainEventHandlerEntry> HandlersFor(Type eventType) =>
        _domainHandlersByEvent.TryGetValue(eventType, out var handlers) ? handlers : [];
}
