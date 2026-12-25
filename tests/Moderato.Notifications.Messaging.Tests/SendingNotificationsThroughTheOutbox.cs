using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Messaging.Abstractions;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Messaging.Tests;

public sealed class SendingNotificationsThroughTheOutbox
{
    private const string Module = "tickets";
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 7, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_queued_notification_waits_in_the_outbox_and_reaches_the_channels_after_the_handler_ran()
    {
        var outbox = new RecordingOutbox();
        var inbox = new RecordingChannel();
        await using var provider = Build(outbox, inbox);
        await using var scope = provider.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredKeyedService<INotifications>(Module)
            .To("u1").Send(new TicketAssigned("T-1")).Queue();

        Assert.Empty(inbox.Sent);
        var published = Assert.IsAssignableFrom<NotificationQueuedIntegrationEvent>(Assert.Single(outbox.Published));
        Assert.Equal("u1", outbox.PartitionKeys.Single());

        var dispatcher = scope.ServiceProvider.GetRequiredService<NotificationDispatcher>();
        var handler = new DispatchQueuedNotification(dispatcher);
        var outcome = await handler.HandleAsync(
            published, new(Guid.NewGuid(), "x", "x", Now, 1), CancellationToken.None);

        Assert.Equal(MessageOutcome.Handled, outcome);
        Assert.Equal("tickets.assigned", Assert.Single(inbox.Sent).TypeKey);
    }

    [Fact]
    public void The_wire_name_of_the_notifications_of_a_module_names_the_module() =>
        Assert.Equal("tickets.notification-queued.v1", NotificationQueuedIntegrationEvent.MessageTypeOf(Module));

    private static ServiceProvider Build(RecordingOutbox outbox, RecordingChannel inbox)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedTime());
        services.AddModeratoNotifications();
        services.AddNotificationType<TicketAssigned>();
        services.AddSingleton<INotificationUsers, Users>();
        services.AddSingleton<INotificationPreferenceStore, NoPreferences>();
        services.AddSingleton<INotificationDigestStore, NoDigests>();
        services.AddSingleton<INotificationChannel>(inbox);
        services.AddKeyedSingleton<IOutbox>(Module, outbox);
        NotificationsMessaging.AddKeyedNotifications<SendingNotificationsThroughTheOutbox>(services, Module);
        return services.BuildServiceProvider();
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class RecordingOutbox : IOutbox
    {
        public List<IIntegrationEvent> Published { get; } = [];

        public List<string?> PartitionKeys { get; } = [];

        public void Publish<TEvent>(TEvent integrationEvent, string? partitionKey)
            where TEvent : class, IIntegrationEvent
        {
            Published.Add(integrationEvent);
            PartitionKeys.Add(partitionKey);
        }
    }

    private sealed class RecordingChannel : INotificationChannel
    {
        public string Key => NotificationChannels.Inbox;

        public string NameKey => "channels.inbox";

        public List<NotificationDelivery> Sent { get; } = [];

        public Task SendAsync(NotificationDelivery delivery, CancellationToken cancellationToken)
        {
            Sent.Add(delivery);
            return Task.CompletedTask;
        }
    }

    private sealed class Users : INotificationUsers
    {
        public Task<NotificationUser?> FindAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult<NotificationUser?>(new("nl", "Europe/Brussels"));
    }

    private sealed class NoPreferences : INotificationPreferenceStore
    {
        public Task<NotificationPreference?> GetAsync(
            string userId, Guid? tenantId, string typeKey, CancellationToken cancellationToken) =>
            Task.FromResult<NotificationPreference?>(null);

        public Task SaveAsync(
            string userId, Guid? tenantId, NotificationPreference preference, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class NoDigests : INotificationDigestStore
    {
        public Task AddAsync(DigestItem item, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<IReadOnlyList<DigestItem>> PendingAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DigestItem>>([]);

        public Task<bool> IsReadAsync(Guid notificationId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task RemoveAsync(IReadOnlyCollection<Guid> notificationIds, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}

internal sealed record TicketAssigned(string Ticket) : INotificationType<TicketAssigned>
{
    public static string Key => "tickets.assigned";

    public static string Description => "A ticket is assigned to you.";

    public static string RecipientRule => "the assignee";

    public static IReadOnlyList<string> Channels => [NotificationChannels.Inbox];

    public NotificationText Title => NotificationText.Of("tickets.assigned.title", ("ticket", Ticket));

    public NotificationText Body => NotificationText.Of("tickets.assigned.body");
}
