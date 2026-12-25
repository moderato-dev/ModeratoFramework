namespace Moderato.Notifications.Abstractions;

/// <summary>A notification type in code: the data of one notification and its text. Implement
/// <see cref="INotificationType{TSelf}"/> on a record.</summary>
public interface INotificationType
{
    /// <summary>The title, a translation key with parameters.</summary>
    NotificationText Title { get; }

    /// <summary>The body, a translation key with parameters.</summary>
    NotificationText Body { get; }

    /// <summary>The item the notification is about; <see langword="null"/> = none.</summary>
    NotificationEntityLink? About => null;

    /// <summary>The text in one channel; by default the title and body for every channel.</summary>
    /// <param name="channel">The channel key.</param>
    /// <returns>The message.</returns>
    NotificationMessage Compose(string channel) => new(Title, Body);
}

/// <summary>What a notification type is, apart from its data: who hears it, in which channels, its actions.</summary>
/// <typeparam name="TSelf">The notification type itself.</typeparam>
public interface INotificationType<TSelf> : INotificationType
    where TSelf : INotificationType<TSelf>
{
    /// <summary>The stable key <c>&lt;module&gt;.&lt;kebab-name&gt;</c>; stored with every waiting notification and
    /// preference.</summary>
    static abstract string Key { get; }

    /// <summary>When it is sent; shown to the admins who set the limits.</summary>
    static abstract string Description { get; }

    /// <summary>The recipient rule in words, such as "the assignee of the ticket".</summary>
    static abstract string RecipientRule { get; }

    /// <summary>The channels the type may use.</summary>
    static virtual IReadOnlyList<string> Channels => [NotificationChannels.Inbox];

    /// <summary>The channels on when nobody chose; a subset of <see cref="Channels"/>.</summary>
    static virtual IReadOnlyList<string> DefaultChannels => TSelf.Channels;

    /// <summary>IsRequired: the user cannot switch it off (a security notice), and mail goes at once.</summary>
    static virtual bool IsRequired => false;

    /// <summary>The actions of the type.</summary>
    static virtual IReadOnlyList<NotificationAction> Actions => [];

    /// <summary>The mail choices a user has; one choice = the user cannot pick.</summary>
    static virtual IReadOnlyList<NotificationFrequency> MailChoices => [NotificationFrequency.Now];

    /// <summary>The mail choice when nobody chose.</summary>
    static virtual NotificationFrequency DefaultMailFrequency => NotificationFrequency.Now;

    /// <summary>What the one-click unsubscribe of a mail switches off.</summary>
    static virtual NotificationUnsubscribeScope Unsubscribe => NotificationUnsubscribeScope.ThisType;

    /// <summary>Whether push text may show details on a locked screen. No default: a type with the push channel must
    /// say.</summary>
    static virtual NotificationLockScreen? LockScreen => null;
}

/// <summary>What one click on the unsubscribe button of a mail switches off.</summary>
public enum NotificationUnsubscribeScope
{
    /// <summary>This type, by mail.</summary>
    ThisType,

    /// <summary>All optional notification mails.</summary>
    AllOptional,
}

/// <summary>What push shows on a locked screen.</summary>
public enum NotificationLockScreen
{
    /// <summary>The title and body.</summary>
    Details,

    /// <summary>A neutral text without details.</summary>
    Neutral,
}
