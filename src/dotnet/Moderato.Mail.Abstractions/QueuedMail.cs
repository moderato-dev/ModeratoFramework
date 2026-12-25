namespace Moderato.Mail.Abstractions;

/// <summary>Everything one mail needs, put in when it is queued: nothing is fetched while sending. Stored encrypted
/// while it waits.</summary>
/// <param name="Template">The name of the mail type.</param>
/// <param name="Model">The model of the mail type, as JSON.</param>
/// <param name="Recipient">The recipient.</param>
/// <param name="Sender">The sender.</param>
/// <param name="QueuedAt">When it was queued.</param>
public sealed record QueuedMail(
    string Template,
    string Model,
    MailRecipient Recipient,
    MailSender Sender,
    DateTimeOffset QueuedAt
)
{
    /// <summary>The language the builder forces.</summary>
    public string? Language { get; init; }

    /// <summary>The tenant the mail was queued in.</summary>
    public Guid? TenantId { get; init; }

    /// <summary>What the one-click unsubscribe of this mail switches off, such as a notification type key; the
    /// unsubscribe handler reads it back.</summary>
    public string? Topic { get; init; }

    /// <summary>Drop the mail when it is sent later than this.</summary>
    public DateTimeOffset? LatestSendAt { get; init; }

    /// <summary>The files to attach; only <c>Clean</c> files are sent.</summary>
    public IReadOnlyList<MailAttachmentRef> Attachments { get; init; } = [];
}
