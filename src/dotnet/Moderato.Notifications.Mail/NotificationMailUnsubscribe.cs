using Moderato.Mail;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Mail;

/// <summary>The one-click unsubscribe of a notification mail (RFC 8058): the mail names the user, not the type, so
/// it switches off the mail of every optional type for that user and tenant.</summary>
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
        foreach (var type in types.All.Where(t => t.Channels.Contains(NotificationChannels.Mail)))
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
