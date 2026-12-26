using Microsoft.Extensions.Logging;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications;

/// <summary>Sends a queued notification to the channels the route allows, in the language of the recipient.</summary>
public sealed partial class NotificationDispatcher(
    NotificationTypes types,
    NotificationRouter router,
    INotificationUsers users,
    INotificationTranslator translator,
    IEnumerable<INotificationChannel> channels,
    ILogger<NotificationDispatcher> logger,
    INotificationDigestStore? digests = null,
    INotificationTextSource? textSource = null
)
{
    private readonly Dictionary<string, INotificationChannel> _channels =
        channels.ToDictionary(c => c.Key, StringComparer.Ordinal);

    /// <summary>Dispatches one notification.</summary>
    /// <param name="notification">The notification.</param>
    /// <param name="cancellationToken">Cancels the dispatch.</param>
    /// <returns>The channels it went to; mail for a summary counts as delivered to the summary.</returns>
    public async Task<IReadOnlyList<string>> DispatchAsync(
        QueuedNotification notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var type = types.Find(notification.TypeKey)
            ?? throw new InvalidOperationException($"Notification type '{notification.TypeKey}' is not registered.");
        var user = await users.FindAsync(notification.UserId, cancellationToken);
        if (user is null)
        {
            LogNotAnAppUser(notification.TypeKey);
            return [];
        }

        var model = types.Read(notification);
        var route = await router.ResolveAsync(type, notification.UserId, notification.TenantId, cancellationToken);
        var language = notification.Language ?? user.Language;
        var sent = new List<string>();
        foreach (var key in route.Channels)
        {
            var delivery = await TranslateAsync(notification, type, model, key, language, cancellationToken);
            if (key == NotificationChannels.Mail && route.MailFrequency.IsSummary
                && (digests is not null || _channels.ContainsKey(key)))
            {
                if (digests is null)
                    throw new InvalidOperationException(MissingNotificationPart.DigestStore(type.Key));

                await digests.AddAsync(new DigestItem(delivery, route.MailFrequency), cancellationToken);
                sent.Add(key);
                continue;
            }

            if (!_channels.TryGetValue(key, out var channel))
            {
                LogChannelMissing(key, notification.TypeKey);
                continue;
            }

            await channel.SendAsync(delivery, cancellationToken);
            sent.Add(key);
        }

        // After all sends: the commit also stores that this message was handled, so a failing channel is tried again.
        foreach (var key in sent)
            if (_channels.TryGetValue(key, out var channel))
                await channel.CommitAsync(cancellationToken);

        return sent;
    }

    private async Task<NotificationDelivery> TranslateAsync(
        QueuedNotification notification, NotificationTypeDefinition type, INotificationType model, string channel,
        string language, CancellationToken cancellationToken)
    {
        var message = model.Compose(channel);
        var title = translator.Translate(message.Title, language);
        // A value of a field is text, never Markdown: the body is rendered as Markdown in every channel.
        var body = translator.Translate(
            message.Body with
            {
                Parameters = message.Body.Parameters.ToDictionary(
                    p => p.Key, p => NotificationMarkdown.EscapeValue(p.Value), StringComparer.Ordinal),
            },
            language);
        // A text an admin wrote wins over the one in code; one that no longer fits the model is skipped.
        if (textSource is not null
            && await textSource.FindAsync(type.Key, channel, language, notification.TenantId, cancellationToken)
                is { } changed)
        {
            var values = NotificationTextRules.ValuesOf(model, language);
            var changedTitle = NotificationTextRules.Render(changed.Title, values);
            var changedBody = NotificationTextRules.Render(
                changed.Body, values.ToDictionary(v => v.Key, v => NotificationMarkdown.EscapeValue(v.Value)));
            if (changedTitle is not null && changedBody is not null)
                (title, body) = (changedTitle, changedBody);
        }

        return new NotificationDelivery(
            notification.Id, type.Key, notification.UserId, channel, language, title, body, notification.CreatedAt)
        {
            TenantId = notification.TenantId,
            About = notification.About,
            Actions = type.Actions
                .Select(a => new NotificationDeliveryAction(
                    a.Key, translator.Translate(NotificationText.Of(a.TitleKey), language), a.CanRunDirectly))
                .ToList(),
            LockScreen = type.LockScreen,
        };
    }

    [LoggerMessage(1, LogLevel.Warning, "Notification {Type} dropped: the recipient is not a user of the app")]
    private partial void LogNotAnAppUser(string type);

    [LoggerMessage(2, LogLevel.Warning, "Channel {Channel} of notification {Type} is not installed and is skipped")]
    private partial void LogChannelMissing(string channel, string type);
}
