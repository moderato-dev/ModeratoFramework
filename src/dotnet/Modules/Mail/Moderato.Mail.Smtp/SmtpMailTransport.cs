using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Smtp;

internal sealed class SmtpMailTransport(
    IOptions<SmtpOptions> options
) : IMailTransport
{
    public string Provider => "smtp";

    public bool IsDevCatcher => options.Value.IsDevCatcher;

    public async Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var client = new SmtpClient();
        await client.ConnectAsync(settings.Host, settings.Port, settings.Security, cancellationToken)
            .ConfigureAwait(false);
        if (!string.IsNullOrEmpty(settings.UserName))
        {
            await client.AuthenticateAsync(settings.UserName, settings.Password ?? "", cancellationToken)
                .ConfigureAwait(false);
        }

        using var message = Build(mail);
        await client.SendAsync(message, cancellationToken).ConfigureAwait(false);
        await client.DisconnectAsync(true, cancellationToken).ConfigureAwait(false);
    }

    internal static MimeMessage Build(OutgoingMail mail)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(mail.FromName, mail.From));
        message.To.Add(new MailboxAddress(mail.ToName, mail.To));
        if (mail.ReplyTo is { } replyTo)
            message.ReplyTo.Add(new MailboxAddress(mail.ReplyToName, replyTo));

        message.Subject = mail.Subject;
        if (mail.ListUnsubscribe is { } unsubscribe)
        {
            message.Headers.Add("List-Unsubscribe", $"<{unsubscribe.AbsoluteUri}>");
            message.Headers.Add("List-Unsubscribe-Post", "List-Unsubscribe=One-Click");
        }

        var body = new BodyBuilder { TextBody = mail.Text, HtmlBody = mail.Html };
        foreach (var file in mail.Attachments)
            body.Attachments.Add(file.Name, file.Content.ToArray(), ContentType.Parse(file.ContentType));

        message.Body = body.ToMessageBody();
        return message;
    }
}
