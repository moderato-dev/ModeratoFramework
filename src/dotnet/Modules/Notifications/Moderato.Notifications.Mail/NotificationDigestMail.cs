using System.Net;
using System.Text;
using Moderato.Mail.Abstractions;

namespace Moderato.Notifications.Mail;

/// <summary>One notification in a summary mail.</summary>
/// <param name="NotificationId">The notification.</param>
/// <param name="Title">The translated title.</param>
/// <param name="Body">The translated body.</param>
public sealed record NotificationDigestEntry(Guid NotificationId, string Title, string Body);

/// <summary>A summary mail: the unread notifications of one user, in the order they came.</summary>
/// <param name="Subject">The translated subject.</param>
/// <param name="Entries">The notifications.</param>
public sealed record NotificationDigestMail(
    string Subject,
    IReadOnlyList<NotificationDigestEntry> Entries
) : IMailTemplate<NotificationDigestMail>
{
    /// <summary>The translated text of the link to the notification preferences; shown when the app has that
    /// page.</summary>
    public string PreferencesTitle { get; init; } = "";

    /// <summary>The name of the mail type.</summary>
    public static string Name => "notifications.digest";

    /// <summary>When it is sent.</summary>
    public static string Description => "The summary of unread notifications, on the schedule the user chose.";

    /// <summary>A notification, not a transactional mail.</summary>
    public static MailKind Kind => MailKind.Notification;

    /// <inheritdoc />
    public MailContent Render(MailContext context)
    {
        var text = new StringBuilder();
        var html = new StringBuilder();
        foreach (var entry in Entries)
        {
            var link = NotificationMailText.Detail(entry.NotificationId, context).AbsoluteUri;
            text.AppendLine(entry.Title).AppendLine(NotificationMarkdown.ToPlainText(entry.Body)).AppendLine(link)
                .AppendLine();
            html.Append("<h2>").Append(WebUtility.HtmlEncode(entry.Title)).Append("</h2>")
                .Append(NotificationMarkdown.ToHtml(entry.Body)).Append("<p><a href=\"")
                .Append(WebUtility.HtmlEncode(link)).Append("\">").Append(WebUtility.HtmlEncode(link))
                .Append("</a></p>");
        }

        NotificationMailText.AppendPreferences(PreferencesTitle, context, text, html);
        return new MailContent(Subject, text.ToString().TrimEnd(), html.ToString());
    }
}
