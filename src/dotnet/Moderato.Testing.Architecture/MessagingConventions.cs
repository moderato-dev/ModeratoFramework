using System.Reflection;
using System.Runtime.CompilerServices;
using Moderato.Messaging.Abstractions;

namespace Moderato.Testing.Architecture;

/// <summary>
/// Convention tests on the messaging wiring of the whole app (ADR-0019). They take the <see cref="IMessagingRegistry"/> the app builds
/// (<c>factory.Services.GetRequiredService&lt;IMessagingRegistry&gt;()</c>), so they see exactly what the modules registered.
/// </summary>
public static class MessagingConventions
{
    private const string RegisteredRule = "Every message handler is registered.";
    private const string PublishedRule = "Every subscribed integration event is published by a module of the app.";

    /// <summary>
    /// Rule: every non-abstract class in <paramref name="assemblies"/> that implements <see cref="IIntegrationEventHandler{TEvent}"/> or
    /// <see cref="IDomainEventHandler{TEvent}"/> is registered (<c>m.On&lt;TEvent&gt;().HandleWith&lt;THandler&gt;()</c>,
    /// <c>m.Handles&lt;TEvent, THandler&gt;()</c>); an unregistered handler never runs.
    /// </summary>
    /// <param name="registry">The app's registry.</param>
    /// <param name="assemblies">The modules' Application assemblies.</param>
    public static void EveryHandlerIsRegistered(IMessagingRegistry registry, IEnumerable<Assembly> assemblies)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(assemblies);
        var registered = registry.Subscriptions.Select(subscription => subscription.HandlerType)
            .Concat(registry.DomainEventHandlers.Select(handler => handler.HandlerType))
            .ToHashSet();
        var offenders = assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
                && !type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false)
                && type.GetInterfaces().Any(IsHandlerInterface)
                && !registered.Contains(type))
            .Select(type => $"{type.FullName ?? type.Name} is registered nowhere: add m.On<TEvent>().HandleWith<{type.Name}>() or m.Handles<TEvent, {type.Name}>() to the module's AddMessaging");

        Convention.Require(RegisteredRule, offenders);
    }

    /// <summary>
    /// Rule: a module subscribes only to integration events a module of the app publishes (<c>m.Publishes&lt;TEvent&gt;()</c>); otherwise
    /// the subscription waits forever. Events another service or system publishes are listed in <paramref name="publishedElsewhere"/>.
    /// </summary>
    /// <param name="registry">The registry of the whole app: every module, also those a worker host runs.</param>
    /// <param name="publishedElsewhere">Integration event types published outside the app.</param>
    public static void EverySubscribedEventIsPublished(IMessagingRegistry registry, params Type[] publishedElsewhere)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(publishedElsewhere);
        var published = registry.Publications.Select(publication => publication.MessageType).ToHashSet(StringComparer.Ordinal);
        var offenders = registry.Subscriptions
            .Where(subscription => !published.Contains(subscription.MessageType) && !publishedElsewhere.Contains(subscription.EventType))
            .Select(subscription => $"{subscription.Name} ({subscription.EventType.Name}) has no publisher: register m.Publishes<{subscription.EventType.Name}>() in the owning module, or list it as published elsewhere");

        Convention.Require(PublishedRule, offenders);
    }

    private static bool IsHandlerInterface(Type contract) =>
        contract.IsGenericType
        && (contract.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>) || contract.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>));
}
