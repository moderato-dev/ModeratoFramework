using System.Text.Json;

namespace Moderato.Mail.Abstractions;

/// <summary>The fluent builder of a mail:
/// <c>mail.To(user).UseTemplate(new ResetPassword(link)).From(profile).Queue()</c>.</summary>
public sealed class MailBuilder
{
    private readonly IMailStager _queue;
    private readonly TimeProvider _time;
    private Guid? _tenantId;
    private readonly MailRecipient _recipient;
    private IMailTemplate? _template;
    private Func<IMailTemplate, QueuedMail>? _create;
    private Type? _type;
    private MailKind _kind;
    private MailSender _sender = MailSender.System;
    private string? _language;
    private string? _topic;
    private readonly List<MailAttachmentRef> _attachments = [];

    /// <summary>Creates the builder; use <see cref="IMail.To"/>.</summary>
    /// <param name="queue">Where the mail goes.</param>
    /// <param name="time">The clock.</param>
    /// <param name="tenantId">The tenant of the current scope.</param>
    /// <param name="recipient">The recipient.</param>
    public MailBuilder(IMailStager queue, TimeProvider time, Guid? tenantId, MailRecipient recipient)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(recipient);
        _queue = queue;
        _time = time;
        _tenantId = tenantId;
        _recipient = recipient;
    }

    /// <summary>The mail type and its data.</summary>
    /// <typeparam name="TTemplate">The mail type, a record.</typeparam>
    /// <param name="model">The data of this mail.</param>
    /// <returns>This builder.</returns>
    public MailBuilder UseTemplate<TTemplate>(TTemplate model)
        where TTemplate : class, IMailTemplate<TTemplate>
    {
        ArgumentNullException.ThrowIfNull(model);
        _template = model;
        _type = typeof(TTemplate);
        _kind = TTemplate.Kind;
        _create = template =>
        {
            var now = _time.GetUtcNow();
            return new QueuedMail(
                TTemplate.Name,
                JsonSerializer.Serialize((TTemplate)template),
                _recipient,
                _sender,
                now)
            {
                Language = _language,
                TenantId = _tenantId,
                Topic = _topic,
                LatestSendAt = TTemplate.LatestSendTime is { } limit ? now + limit : null,
                Attachments = [.. _attachments],
            };
        };
        return this;
    }

    /// <summary>Sets the sender; default <see cref="MailSender.System"/>.</summary>
    /// <param name="sender">The sender.</param>
    /// <returns>This builder.</returns>
    public MailBuilder From(MailSender sender)
    {
        ArgumentNullException.ThrowIfNull(sender);
        _sender = sender;
        return this;
    }

    /// <summary>Forces the language of the mail, over that of the recipient.</summary>
    /// <param name="language">The language, such as <c>nl</c>.</param>
    /// <returns>This builder.</returns>
    public MailBuilder InLanguage(string language)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        _language = language;
        return this;
    }

    /// <summary>Queues the mail in this tenant, over the tenant of the current scope: for senders that serve several
    /// tenants in one run.</summary>
    /// <param name="tenantId">The tenant, or <see langword="null"/> for the host scope.</param>
    /// <returns>This builder.</returns>
    public MailBuilder InTenant(Guid? tenantId)
    {
        _tenantId = tenantId;
        return this;
    }

    /// <summary>Names what the one-click unsubscribe of this mail switches off, such as a notification type
    /// key.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>This builder.</returns>
    public MailBuilder WithUnsubscribeTopic(string topic)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        _topic = topic;
        return this;
    }

    /// <summary>Attaches a file of the files package (ML-19); it must be <c>Clean</c> when the mail is sent.</summary>
    /// <param name="file">The file.</param>
    /// <returns>The builder.</returns>
    public MailBuilder Attach(MailAttachmentRef file)
    {
        ArgumentNullException.ThrowIfNull(file);
        _attachments.Add(file);
        return this;
    }

    /// <summary>Stages the mail in the unit of work of the module; it is sent after the caller commits.</summary>
    /// <exception cref="InvalidOperationException">No <see cref="UseTemplate{TTemplate}"/> yet.</exception>
    public void Queue()
    {
        if (_template is null || _create is null || _type is null)
            throw new InvalidOperationException("A mail needs a mail type: call UseTemplate(...) before Queue().");

        _queue.Stage(_create(_template), _kind, _type);
    }
}
