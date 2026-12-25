using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications;

/// <summary>An app user as notifications see them.</summary>
/// <param name="Language">The language.</param>
/// <param name="TimeZone">The time zone (IANA).</param>
public sealed record NotificationUser(string Language, string TimeZone);

/// <summary>Finds the users of the app. Notifications are only for them: no user, no notification.</summary>
public interface INotificationUsers
{
    /// <summary>Reads a user.</summary>
    /// <param name="userId">The user ID.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The user, or <see langword="null"/> when there is none.</returns>
    Task<NotificationUser?> FindAsync(string userId, CancellationToken cancellationToken);
}

/// <summary>Translates a <see cref="NotificationText"/>; the app connects its localization.</summary>
public interface INotificationTranslator
{
    /// <summary>Translates the text.</summary>
    /// <param name="text">The key and parameters.</param>
    /// <param name="language">The language.</param>
    /// <returns>The text.</returns>
    string Translate(NotificationText text, string language);
}

/// <summary>What the app or the tenant sets for one type: limits and defaults, over those of the type
/// (the settings layers, ADR-0058). Everything optional.</summary>
public sealed record NotificationTypePolicy
{
    /// <summary>No limits, no defaults.</summary>
    public static NotificationTypePolicy None { get; } = new();

    /// <summary>Channels that are not possible for the type here; they are never used.</summary>
    public IReadOnlySet<string> DisabledChannels { get; init; } = new HashSet<string>();

    /// <summary>Overrides whether the type is required.</summary>
    public bool? IsRequired { get; init; }

    /// <summary>Overrides the default channels.</summary>
    public IReadOnlyList<string>? DefaultChannels { get; init; }

    /// <summary>Overrides the default mail choice.</summary>
    public NotificationFrequency? DefaultMailFrequency { get; init; }

    /// <summary>Whether the user may pick; <see langword="null"/> = when the type offers more than one.</summary>
    public bool? CanUserChoose { get; init; }
}

/// <summary>Reads the policy of a type for a tenant (or the host when <see langword="null"/>).</summary>
public interface INotificationPolicy
{
    /// <summary>Reads the policy.</summary>
    /// <param name="typeKey">The key of the type.</param>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The policy.</returns>
    Task<NotificationTypePolicy> GetAsync(string typeKey, Guid? tenantId, CancellationToken cancellationToken);
}

/// <summary>What one user chose for one type. A missing channel = no choice.</summary>
/// <param name="TypeKey">The key of the type.</param>
/// <param name="Channels">Per channel: on or off.</param>
/// <param name="MailFrequency">The mail choice, if made.</param>
public sealed record NotificationPreference(
    string TypeKey,
    IReadOnlyDictionary<string, bool> Channels,
    NotificationFrequency? MailFrequency
);

/// <summary>Stores the choices of users.</summary>
public interface INotificationPreferenceStore
{
    /// <summary>Reads the choice of a user for a type; null when none.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="tenantId">The tenant: choices are per open tenant.</param>
    /// <param name="typeKey">The key of the type.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    Task<NotificationPreference?> GetAsync(
        string userId, Guid? tenantId, string typeKey, CancellationToken cancellationToken);

    /// <summary>Saves a choice.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="preference">The choice.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    Task SaveAsync(
        string userId, Guid? tenantId, NotificationPreference preference, CancellationToken cancellationToken);
}

/// <summary>A notification that waits for a summary mail.</summary>
/// <param name="Delivery">The notification, translated.</param>
/// <param name="Frequency">The schedule of the user when it was queued.</param>
public sealed record DigestItem(NotificationDelivery Delivery, NotificationFrequency Frequency);

/// <summary>Holds the notifications that wait for a summary mail. Adding and removing store at once: nobody saves
/// after the store.</summary>
public interface INotificationDigestStore
{
    /// <summary>Adds an item.</summary>
    /// <param name="item">The item.</param>
    /// <param name="cancellationToken">Cancels the add.</param>
    /// <returns>A task.</returns>
    Task AddAsync(DigestItem item, CancellationToken cancellationToken);

    /// <summary>Reads everything that waits.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The items.</returns>
    Task<IReadOnlyList<DigestItem>> PendingAsync(CancellationToken cancellationToken);

    /// <summary>Whether the user has read the item in the inbox; summary mails skip read items.</summary>
    /// <param name="notificationId">The notification.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns><see langword="true"/> when read.</returns>
    Task<bool> IsReadAsync(Guid notificationId, CancellationToken cancellationToken);

    /// <summary>Removes the items that were sent or skipped.</summary>
    /// <param name="notificationIds">The notifications.</param>
    /// <param name="cancellationToken">Cancels the remove.</param>
    /// <returns>A task.</returns>
    Task RemoveAsync(IReadOnlyCollection<Guid> notificationIds, CancellationToken cancellationToken);
}

/// <summary>Another place where a user can read a notification, such as the inbox; summary mails skip what it
/// reports as read.</summary>
public interface INotificationReadState
{
    /// <summary>Whether the user has read the notification.</summary>
    /// <param name="notificationId">The notification.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns><see langword="true"/> when read.</returns>
    Task<bool> IsReadAsync(Guid notificationId, CancellationToken cancellationToken);
}

/// <summary>Sends one summary mail; the mail channel implements it.</summary>
public interface INotificationDigestSender
{
    /// <summary>Sends the summary, or stores it to be sent: its items are removed after this.</summary>
    /// <param name="digest">The summary.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>A task.</returns>
    Task SendAsync(NotificationDigest digest, CancellationToken cancellationToken);
}

/// <summary>One summary mail: the unread notifications of one user in one tenant, grouped by type.</summary>
/// <param name="UserId">The recipient.</param>
/// <param name="Language">The language.</param>
/// <param name="Groups">Per type, the notifications.</param>
public sealed record NotificationDigest(
    string UserId,
    string Language,
    IReadOnlyList<IGrouping<string, NotificationDelivery>> Groups
)
{
    /// <summary>The tenant of the notifications: a summary never mixes tenants.</summary>
    public Guid? TenantId { get; init; }
}
