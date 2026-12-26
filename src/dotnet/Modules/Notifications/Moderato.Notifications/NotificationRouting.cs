using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications;

/// <summary>Where one notification goes: the channels that are on and, for mail, when.</summary>
/// <param name="Channels">The channels that are on.</param>
/// <param name="MailFrequency">When mail goes; irrelevant without the mail channel.</param>
public sealed record NotificationRoute(IReadOnlyList<string> Channels, NotificationFrequency MailFrequency);

/// <summary>Decides the route from the type, the policy of app or tenant and the user's choice.</summary>
public sealed class NotificationRouter(
    INotificationPolicy policy,
    INotificationPreferenceStore preferences
)
{
    /// <summary>Resolves the route of a notification type for a user.</summary>
    /// <param name="type">The type.</param>
    /// <param name="userId">The user.</param>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async Task<NotificationRoute> ResolveAsync(
        NotificationTypeDefinition type, string userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(type);
        var limits = await policy.GetAsync(type.Key, tenantId, cancellationToken);
        var required = limits.IsRequired ?? type.IsRequired;
        var allowed = type.Channels.Where(c => !limits.DisabledChannels.Contains(c)).ToList();
        var defaults = (limits.DefaultChannels ?? type.DefaultChannels).Where(allowed.Contains).ToList();
        var defaultMail = limits.DefaultMailFrequency ?? type.DefaultMailFrequency;
        if (required)
        {
            // A required notice always arrives: the own defaults, then the type's, then any channel that is allowed.
            var typeDefaults = type.DefaultChannels.Where(allowed.Contains).ToList();
            var channelsOfRequired = defaults.Count > 0 ? defaults : typeDefaults.Count > 0 ? typeDefaults : allowed;
            return channelsOfRequired.Count > 0
                ? new(channelsOfRequired, NotificationFrequency.Now)
                : throw new InvalidOperationException(
                    $"Required notification type '{type.Key}' has no channel left: the policy disables them all.");
        }

        var choice = await preferences.GetAsync(userId, tenantId, type.Key, cancellationToken);
        var mayChoose = limits.CanUserChoose ?? type.MailChoices.Count > 1;
        var picked = choice?.MailFrequency;
        var pickable = picked is not null && type.MailChoices.Contains(picked);
        var frequency = picked == NotificationFrequency.Off || (mayChoose && pickable) ? picked! : defaultMail;
        var channels = allowed
            .Where(c => choice is not null && choice.Channels.TryGetValue(c, out var on) ? on : defaults.Contains(c))
            .Where(c => c != NotificationChannels.Mail || frequency != NotificationFrequency.Off)
            .ToList();
        return new(channels, frequency);
    }
}
