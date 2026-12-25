namespace Moderato.Notifications.Abstractions;

/// <summary>A notification ready for one channel: translated in the language of the recipient.</summary>
/// <param name="Id">The ID of the notification.</param>
/// <param name="TypeKey">The key of the type.</param>
/// <param name="UserId">The recipient.</param>
/// <param name="Channel">The channel.</param>
/// <param name="Language">The language of the texts.</param>
/// <param name="Title">The translated title.</param>
/// <param name="Body">The translated body.</param>
/// <param name="CreatedAt">When it was queued.</param>
public sealed record NotificationDelivery(
    Guid Id,
    string TypeKey,
    string UserId,
    string Channel,
    string Language,
    string Title,
    string Body,
    DateTimeOffset CreatedAt
)
{
    /// <summary>The tenant.</summary>
    public Guid? TenantId { get; init; }

    /// <summary>The item it is about.</summary>
    public NotificationEntityLink? About { get; init; }

    /// <summary>The actions of the type, with translated titles.</summary>
    public IReadOnlyList<NotificationDeliveryAction> Actions { get; init; } = [];

    /// <summary>Whether push may show the text on a locked screen.</summary>
    public NotificationLockScreen? LockScreen { get; init; }
}

/// <summary>An action with its translated title.</summary>
/// <param name="Key">The key of the action.</param>
/// <param name="Title">The translated title.</param>
/// <param name="CanRunDirectly">Whether the action may run straight from a mail or push.</param>
public sealed record NotificationDeliveryAction(string Key, string Title, bool CanRunDirectly);

/// <summary>A channel: the code that sends in one way (inbox, mail, push). Each is its own package.</summary>
public interface INotificationChannel
{
    /// <summary>The key, such as <see cref="NotificationChannels.Mail"/>.</summary>
    string Key { get; }

    /// <summary>The translation key of the name shown in the preferences.</summary>
    string NameKey { get; }

    /// <summary>Sends one notification. A channel that only stages it (an outbox) stores it in
    /// <see cref="CommitAsync"/>.</summary>
    /// <param name="delivery">The notification.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>A task.</returns>
    Task SendAsync(NotificationDelivery delivery, CancellationToken cancellationToken);

    /// <summary>Called once, after every channel of the notification has sent. By default nothing.</summary>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task.</returns>
    Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
