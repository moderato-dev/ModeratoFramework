using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Messaging;

/// <summary>Lets a module queue notifications through its outbox.</summary>
public static class NotificationsMessaging
{
    /// <summary>The module queues notifications: its keyed <see cref="INotifications"/> stages them in its outbox.
    /// The notifications module lists it in <c>UsedBy</c> and subscribes <see cref="DispatchQueuedNotification"/>.
    /// </summary>
    /// <typeparam name="TModule">The module class: tells the module's event type from that of others.</typeparam>
    /// <param name="builder">The module's messaging.</param>
    /// <returns>The builder.</returns>
    public static ModuleMessagingBuilder UseNotifications<TModule>(this ModuleMessagingBuilder builder)
        where TModule : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        var module = builder.Module;
        builder.PublishesAs<ModuleNotificationQueued<TModule>>(
            NotificationQueuedIntegrationEvent.MessageTypeOf(module));
        AddKeyedNotifications<TModule>(builder.Services, module);
        return builder;
    }

    internal static void AddKeyedNotifications<TModule>(IServiceCollection services, string module) =>
        services.AddKeyedScoped<INotifications>(module, (provider, _) => new OutboxNotifications(
            new OutboxNotificationStager<TModule>(provider.GetRequiredKeyedService<IOutbox>(module)),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetService<ITenantContext>()));

    private sealed class OutboxNotifications(
        INotificationStager stager,
        TimeProvider time,
        ITenantContext? tenant
    ) : INotifications
    {
        public NotificationBuilder To(string userId) => new(stager, time, tenant?.TenantId?.Value, userId);
    }
}

internal sealed class OutboxNotificationStager<TModule>(
    IOutbox outbox
) : INotificationStager
{
    public void Stage(QueuedNotification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        outbox.Publish(
            new ModuleNotificationQueued<TModule> { Payload = JsonSerializer.Serialize(notification) },
            notification.UserId);
    }
}
