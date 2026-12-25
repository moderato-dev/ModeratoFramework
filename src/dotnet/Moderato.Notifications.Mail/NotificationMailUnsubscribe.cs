using Moderato.Mail;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Mail;

/// <summary>The one-click unsubscribe of a notification mail (RFC 8058). A mail of one type names that type: the
/// click switches off that type, or all optional types when the client app chose
/// <see cref="MailUnsubscribeScope.AllOptional"/> or the type says
/// <see cref="NotificationUnsubscribeScope.AllOptional"/>. A summary mail names no type and holds several:
/// its click switches off the mail of all optional types.</summary>
public sealed class NotificationMailUnsubscribe(
    NotificationTypes types,
    INotificationPolicy policy,
    INotificationPreferenceStore preferences
) : IMailUnsubscribeHandler
{
    /// <inheritdoc />
    public async Task UnsubscribeAsync(MailUnsubscription unsubscription, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(unsubscription);
        var userId = unsubscription.Recipient.Id;
        var tenantId = unsubscription.TenantId;
        var named = unsubscription.Topic is { } topic ? types.Find(topic) : null;
        var thisTypeOnly = named is not null
            && unsubscription.Scope == MailUnsubscribeScope.ThisType
            && named.Unsubscribe == NotificationUnsubscribeScope.ThisType;
        var targets = thisTypeOnly
            ? [named!]
            : types.All.Where(t => t.Channels.Contains(NotificationChannels.Mail)).ToList();
        foreach (var type in targets)
        {
            var limits = await policy.GetAsync(type.Key, tenantId, cancellationToken);
            if (limits.IsRequired ?? type.IsRequired)
                continue;

            var current = await preferences.GetAsync(userId, tenantId, type.Key, cancellationToken);
            await preferences.SaveAsync(
                userId,
                tenantId,
                new NotificationPreference(
                    type.Key, current?.Channels ?? new Dictionary<string, bool>(), NotificationFrequency.Off),
                cancellationToken);
        }
    }
}
