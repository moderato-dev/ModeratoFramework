using Azure;
using Azure.Communication.Email;
using Azure.Core;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.AzureCommunication;

internal sealed class AzureCommunicationMailTransport : IMailTransport
{
    private readonly EmailClient _client;

    public AzureCommunicationMailTransport(
        IOptions<AzureCommunicationOptions> options,
        TokenCredential? hostCredential)
    {
        var settings = options.Value;
        _client = settings.Endpoint is { } endpoint
            ? new EmailClient(
                endpoint,
                settings.Credential ?? hostCredential ?? throw new InvalidOperationException(
                    $"{AzureCommunicationOptions.SectionName}:Endpoint needs a TokenCredential: set "
                    + $"{nameof(AzureCommunicationOptions)}.{nameof(AzureCommunicationOptions.Credential)} or register "
                    + "one in the host (e.g. a ManagedIdentityCredential from Azure.Identity)."))
            : new EmailClient(settings.ConnectionString);
    }

    public string Provider => "azure";

    // Started: the service accepted the mail; delivery status is a later feature.
    public Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken) =>
        _client.SendAsync(WaitUntil.Started, Build(mail), cancellationToken);

    internal static EmailMessage Build(OutgoingMail mail)
    {
        var content = new EmailContent(mail.Subject) { PlainText = mail.Text, Html = mail.Html };
        var recipients = new EmailRecipients([new EmailAddress(mail.To, mail.ToName)]);
        var message = new EmailMessage(mail.From, recipients, content);
        if (mail.ReplyTo is { } replyTo)
            message.ReplyTo.Add(new EmailAddress(replyTo, mail.ReplyToName));

        if (mail.ListUnsubscribe is { } unsubscribe)
        {
            message.Headers["List-Unsubscribe"] = $"<{unsubscribe.AbsoluteUri}>";
            message.Headers["List-Unsubscribe-Post"] = "List-Unsubscribe=One-Click";
        }

        foreach (var file in mail.Attachments)
        {
            var data = BinaryData.FromBytes(file.Content);
            message.Attachments.Add(new EmailAttachment(file.Name, file.ContentType, data));
        }

        return message;
    }
}
