using System.Reflection;
using System.Runtime.CompilerServices;
using Moderato.Contracts;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;

namespace Moderato.Testing.Architecture;

/// <summary>
/// Convention tests on the messaging wiring of the whole app (ADR-0019). They take the <see cref="IMessagingRegistry"/>
/// the app builds (<c>factory.Services.GetRequiredService&lt;IMessagingRegistry&gt;()</c>), so they see exactly what
/// the modules registered.
/// </summary>
public static class MessagingConventions
{
    private const string RegisteredRule = "Every message handler is registered.";
    private const string PublishedRule = "Every subscribed integration event is published by a module of the app.";

    /// <summary>
    /// Rule: every non-abstract class in <paramref name="assemblies"/> is registered for every event it handles
    /// (<see cref="IIntegrationEventHandler{TEvent}"/>, <see cref="IDomainEventHandler{TEvent}"/>)
    /// (<c>m.On&lt;TEvent&gt;().HandleWith&lt;THandler&gt;()</c>, <c>m.Handles&lt;TEvent, THandler&gt;()</c>); an
    /// unregistered handler never runs.
    /// </summary>
    /// <param name="registry">The app's registry.</param>
    /// <param name="assemblies">The modules' Application assemblies.</param>
    public static void EveryHandlerIsRegistered(IMessagingRegistry registry, IEnumerable<Assembly> assemblies)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(assemblies);
        var registered = registry.Subscriptions.Select(
            subscription => (subscription.HandlerType, subscription.EventType))
            .Concat(registry.DomainEventHandlers.Select(handler => (handler.HandlerType, handler.EventType)))
            .ToHashSet();
        var offenders = assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
                && !type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            .SelectMany(
                type => type.GetInterfaces().Where(IsHandlerInterface).Select(
                    contract => (Handler: type, Event: contract.GetGenericArguments()[0])))
            .Where(pair => !registered.Contains((pair.Handler, pair.Event)))
            .Select(
                pair => $"{pair.Handler.FullName ?? pair.Handler.Name} for {pair.Event.Name} is registered nowhere: "
                    + $"add m.On<{pair.Event.Name}>().HandleWith<{pair.Handler.Name}>() or "
                        + $"m.Handles<{pair.Event.Name}, {pair.Handler.Name}>() to the module's AddMessaging");

        Convention.Require(RegisteredRule, offenders);
    }

    /// <summary>
    /// Rule: a module subscribes only to integration events a module of the app publishes
    /// (<c>m.Publishes&lt;TEvent&gt;()</c>); otherwise the subscription waits forever. Events another service or system
    /// publishes are listed in <paramref name="publishedElsewhere"/>.
    /// </summary>
    /// <param name="registry">The registry of the whole app: every module, also those a worker host runs.</param>
    /// <param name="publishedElsewhere">Integration event types published outside the app.</param>
    /// <exception cref="ArgumentException">A listed type is no integration event.</exception>
    public static void EverySubscribedEventIsPublished(IMessagingRegistry registry, params Type[] publishedElsewhere)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(publishedElsewhere);
        var notEvents =
            publishedElsewhere.Where(type => !typeof(IIntegrationEvent).IsAssignableFrom(type)).Select(
                type => type.Name).ToList();
        if (notEvents.Count > 0)
        {
            throw new ArgumentException(
                "Published elsewhere lists types that are no integration events (IIntegrationEvent): "
                + $"{string.Join(", ", notEvents)}.",
                nameof(publishedElsewhere));
        }

        var published =
            registry.Publications.Select(publication => publication.MessageType).ToHashSet(StringComparer.Ordinal);
        var offenders = registry.Subscriptions
            .Where(
                subscription => !published.Contains(subscription.MessageType) && !publishedElsewhere.Contains(
                    subscription.EventType))
            .Select(
                subscription => $"{subscription.Name} ({subscription.EventType.Name}) has no publisher: register "
                    + $"m.Publishes<{subscription.EventType.Name}>() in the owning module, or list it as published "
                        + "elsewhere");

        Convention.Require(PublishedRule, offenders);
    }

    private static bool IsHandlerInterface(Type contract) =>
        contract.IsGenericType
        && (contract.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>)
        || contract.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>));
}
