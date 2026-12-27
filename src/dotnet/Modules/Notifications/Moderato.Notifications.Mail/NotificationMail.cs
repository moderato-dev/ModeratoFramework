using System.Net;
using System.Text;
using Moderato.Mail.Abstractions;

namespace Moderato.Notifications.Mail;

/// <summary>One notification as a mail. Optional notifications get the one-click unsubscribe.</summary>
/// <param name="NotificationId">The notification: its detail screen is linked.</param>
/// <param name="Title">The translated title, the subject.</param>
/// <param name="Body">The translated body.</param>
/// <param name="Actions">The titles of the actions; the mail only names them, the user confirms in the app.</param>
public sealed record NotificationMail(
    Guid NotificationId,
    string Title,
    string Body,
    IReadOnlyList<string> Actions
) : IMailTemplate<NotificationMail>
{
    /// <summary>The translated text of the link to the notification preferences; shown when the app has that
    /// page.</summary>
    public string PreferencesTitle { get; init; } = "";

    /// <summary>The name of the mail type.</summary>
    public static string Name => "notifications.notification";

    /// <summary>When it is sent.</summary>
    public static string Description => "A notification of the app that a user receives by mail.";

    /// <summary>A notification, not a transactional mail.</summary>
    public static MailKind Kind => MailKind.Notification;

    /// <inheritdoc />
    public MailContent Render(MailContext context) => NotificationMailText.Render(this, context);
}

/// <summary>A notification the user cannot switch off: its mail has no unsubscribe button.</summary>
/// <param name="NotificationId">The notification.</param>
/// <param name="Title">The translated title, the subject.</param>
/// <param name="Body">The translated body.</param>
/// <param name="Actions">The titles of the actions.</param>
public sealed record RequiredNotificationMail(
    Guid NotificationId,
    string Title,
    string Body,
    IReadOnlyList<string> Actions
) : IMailTemplate<RequiredNotificationMail>
{
    /// <summary>The translated text of the link to the notification preferences; shown when the app has that
    /// page.</summary>
    public string PreferencesTitle { get; init; } = "";

    /// <summary>The name of the mail type.</summary>
    public static string Name => "notifications.required-notification";

    /// <summary>When it is sent.</summary>
    public static string Description => "A required notification (such as a security notice) by mail.";

    /// <summary>A notification, not a transactional mail.</summary>
    public static MailKind Kind => MailKind.Notification;

    /// <summary>The user cannot switch it off.</summary>
    public static bool IsRequired => true;

    /// <inheritdoc />
    public MailContent Render(MailContext context) =>
        NotificationMailText.Render(
            new NotificationMail(NotificationId, Title, Body, Actions) { PreferencesTitle = PreferencesTitle },
            context);
}

internal static class NotificationMailText
{
    public static MailContent Render(NotificationMail mail, MailContext context)
    {
        var link = Detail(mail.NotificationId, context);
        var text = new StringBuilder().AppendLine(mail.Title).AppendLine()
            .AppendLine(NotificationMarkdown.ToPlainText(mail.Body));
        var html = new StringBuilder("<h1>").Append(Encode(mail.Title)).Append("</h1>")
            .Append(NotificationMarkdown.ToHtml(mail.Body));
        if (mail.Actions.Count > 0)
        {
            text.AppendLine();
            html.Append("<ul>");
            foreach (var action in mail.Actions)
            {
                text.Append("- ").AppendLine(action);
                html.Append("<li>").Append(Encode(action)).Append("</li>");
            }

            html.Append("</ul>");
        }

        text.AppendLine().Append(link.AbsoluteUri);
        html.Append("<p><a href=\"").Append(Encode(link.AbsoluteUri)).Append("\">").Append(Encode(link.AbsoluteUri))
            .Append("</a></p>");
        AppendPreferences(mail.PreferencesTitle, context, text, html);
        return new MailContent(mail.Title, text.ToString(), html.ToString());
    }

    // On the address of the tenant: from the start of the app, not from its root.
    internal static Uri Detail(Guid notificationId, MailContext context) =>
        new(context.Links.Home, NotificationPaths.Detail(notificationId).TrimStart('/'));

    internal static void AppendPreferences(
        string title, MailContext context, StringBuilder text, StringBuilder html)
    {
        if (context.Links.NotificationPreferences is not { } page)
            return;

        text.AppendLine().AppendLine().Append(title).Append(": ").Append(page.AbsoluteUri);
        html.Append("<p><a href=\"").Append(Encode(page.AbsoluteUri)).Append("\">").Append(Encode(title))
            .Append("</a></p>");
    }

    internal static string Encode(string value) => WebUtility.HtmlEncode(value);
}
