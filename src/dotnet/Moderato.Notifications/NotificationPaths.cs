namespace Moderato.Notifications;

/// <summary>The app paths of notifications: every notification has its own URL (ADR-0071).</summary>
public static class NotificationPaths
{
    /// <summary>The detail screen of a notification: where a mail, a link or a push opens the app.</summary>
    /// <param name="notificationId">The notification.</param>
    /// <returns>The path, <c>/notifications/{id}</c>.</returns>
    public static string Detail(Guid notificationId) => $"/notifications/{notificationId}";
}
