using Moderato.Notifications.Abstractions;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>Tells a user that an application they had not connected yet got access to their account.</summary>
/// <param name="Application">The name of the application, else its client ID.</param>
/// <param name="ClientId">The client ID: the name of an application that is not verified proves nothing.</param>
public sealed record ApplicationConnectedNotification(
    string Application,
    string ClientId
) : INotificationType<ApplicationConnectedNotification>
{
    /// <inheritdoc />
    public static string Key => "authorization-server.application-connected";

    /// <inheritdoc />
    public static string Description => "A new application got access to the account of a user.";

    /// <inheritdoc />
    public static string RecipientRule => "the user the application works for";

    /// <inheritdoc />
    public static IReadOnlyList<string> Channels => [NotificationChannels.Inbox, NotificationChannels.Mail];

    /// <inheritdoc />
    public static bool IsRequired => true;

    /// <inheritdoc />
    public NotificationText Title => NotificationText.Of($"{Key}.title", ("application", Application));

    /// <inheritdoc />
    public NotificationText Body => NotificationText.Of(
        $"{Key}.body",
        ("application", Application),
        ("clientId", ClientId));
}
