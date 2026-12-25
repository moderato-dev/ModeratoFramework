namespace Moderato.Notifications.Abstractions;

/// <summary>The keys of the channels the framework ships; an app can add its own.</summary>
public static class NotificationChannels
{
    /// <summary>The app inbox (the bell).</summary>
    public const string Inbox = "inbox";

    /// <summary>Mail, on top of the mail module (ADR-0070).</summary>
    public const string Mail = "mail";

    /// <summary>Web push (PWA).</summary>
    public const string Push = "push";
}
