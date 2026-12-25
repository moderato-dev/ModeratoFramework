using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail;

/// <summary>What happened to a mail that was due.</summary>
public enum MailDeliveryStatus
{
    /// <summary>The provider accepted it.</summary>
    Sent,

    /// <summary>It was too late (its latest send time passed): dropped and logged.</summary>
    Dropped,

    /// <summary>The tenant limit is reached: try again after <see cref="MailDeliveryResult.RetryAfter"/>.</summary>
    Throttled,
}

/// <summary>The result of <see cref="MailDelivery.DeliverAsync"/>.</summary>
/// <param name="Status">What happened.</param>
public sealed record MailDeliveryResult(MailDeliveryStatus Status)
{
    /// <summary>For <see cref="MailDeliveryStatus.Throttled"/>: when to try again.</summary>
    public TimeSpan RetryAfter { get; init; }
}

/// <summary>A mail could not be sent. The message holds the mail type and kind of failure, never mail data.</summary>
public sealed class MailSendException : Exception
{
    /// <summary>Creates the exception.</summary>
    public MailSendException()
        : base("Sending a mail failed.")
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message; no mail data.</param>
    public MailSendException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message; no mail data.</param>
    /// <param name="innerException">The cause; the inner exception is not kept.</param>
    public MailSendException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Sends one queued mail: decrypts it, writes it now, in the right language and from the right sender, and
/// hands it to the provider. Used by the send job of the mail module.</summary>
public sealed class MailDelivery(
    IMailVault vault,
    MailTemplates templates,
    IMailRenderer renderer,
    IMailTransport transport,
    IMailThrottle throttle,
    IEnumerable<IMailRecipientLanguage> languages,
    IOptions<MailOptions> options,
    TimeProvider time,
    ILogger<MailDelivery> logger,
    IMailTenantSource? tenants = null,
    IMailAttachmentSource? attachments = null,
    MailUnsubscribeTokens? unsubscribe = null
)
{
    /// <summary>Sends the mail in <paramref name="payload"/>.</summary>
    /// <param name="payload">The encrypted mail.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>What happened.</returns>
    /// <exception cref="MailSendException">Sending failed; the job tries again.</exception>
    public async Task<MailDeliveryResult> DeliverAsync(string payload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payload);
        var mail = Read(payload);
        var now = time.GetUtcNow();
        if (mail.LatestSendAt is { } latest && now > latest)
        {
            logger.MailTooLate(mail.Template, latest);
            return new(MailDeliveryStatus.Dropped);
        }

        if (!throttle.TryAcquire(mail.TenantId, transport.Provider, out var retryAfter))
            return new(MailDeliveryStatus.Throttled) { RetryAfter = retryAfter };

        try
        {
            var outgoing = await BuildAsync(mail, now, cancellationToken).ConfigureAwait(false);
            await transport.SendAsync(outgoing, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var kind = exception.GetType().Name;
            logger.MailFailed(mail.Template, transport.Provider, kind);
            throw new MailSendException($"Sending mail '{mail.Template}' failed ({kind}).");
        }

        return new(MailDeliveryStatus.Sent);
    }

    /// <summary>The mail type of a waiting mail, for logs and lists; <c>unreadable</c> when not decryptable.</summary>
    /// <param name="payload">The encrypted mail.</param>
    /// <returns>The name of the mail type.</returns>
    public string TemplateOf(string payload) => TryRead(payload)?.Template ?? "unreadable";

    /// <summary>The tenant a waiting mail was queued in.</summary>
    /// <param name="payload">The encrypted mail.</param>
    /// <returns>The tenant ID, or <see langword="null"/> for the host scope or an unreadable mail.</returns>
    public Guid? TenantOf(string payload) => TryRead(payload)?.TenantId;

    private QueuedMail? TryRead(string payload)
    {
        try
        {
            return Read(payload);
        }
        catch (MailSendException)
        {
            return null;
        }
    }

    private QueuedMail Read(string payload)
    {
        try
        {
            return JsonSerializer.Deserialize<QueuedMail>(vault.Unprotect(payload))
                ?? throw new InvalidOperationException("empty");
        }
        catch (Exception exception) when (exception is InvalidOperationException or JsonException)
        {
            throw new MailSendException($"A waiting mail cannot be read ({exception.GetType().Name}).");
        }
    }

    private async Task<OutgoingMail> BuildAsync(
        QueuedMail mail,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var mailType = templates.Read(mail);
        var registration = templates.Find(mail.Template);
        var recipient = mail.Recipient;
        var language = mail.Language ?? mailType.Language ?? await LanguageOfAsync(recipient, cancellationToken)
            .ConfigureAwait(false) ?? settings.DefaultLanguage;
        var sender = SenderOf(mail.Sender, settings);
        var baseUrl = settings.AppUrl!;
        var tenant = mail.TenantId is { } tenantId && tenants is not null
            ? await tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false)
            : null;
        var context = new MailContext(
            new MailApp(settings.AppName, baseUrl),
            tenant,
            new MailRecipientContext(
                recipient.DisplayName ?? recipient.Address,
                language,
                recipient.TimeZone ?? settings.DefaultTimeZone),
            new MailLinks(
                new Uri(baseUrl, settings.SignInPath),
                new Uri(baseUrl, settings.AccountPath),
                new Uri(baseUrl, settings.NotificationPreferencesPath)),
            now,
            new MailSenderContext(mail.Sender.Profile, sender.From.DisplayName, sender.From.Address))
        {
            Kind = registration?.Kind ?? MailKind.Transactional,
        };
        var content = await renderer.RenderAsync(mailType, context, cancellationToken).ConfigureAwait(false);
        var protection = settings.Protection;
        var redirect = protection.IsOn && !protection.Allows(recipient.Address);
        return new OutgoingMail(
            sender.From.Address,
            redirect ? protection.TestMailbox! : recipient.Address,
            redirect ? $"[to: {recipient.Address}] {content.Subject}" : content.Subject,
            content.Text)
        {
            FromName = sender.From.DisplayName,
            ToName = redirect ? null : recipient.DisplayName,
            ReplyTo = sender.ReplyTo?.Address,
            ReplyToName = sender.ReplyTo?.DisplayName,
            Html = content.Html,
            ListUnsubscribe = registration is { Kind: MailKind.Notification, IsRequired: false }
                ? unsubscribe?.Create(recipient, mail.Template, mail.TenantId, mail.Topic)
                : null,
            Attachments = await OpenAttachmentsAsync(mail, cancellationToken).ConfigureAwait(false),
        };
    }

    private async Task<IReadOnlyList<OutgoingAttachment>> OpenAttachmentsAsync(
        QueuedMail mail,
        CancellationToken cancellationToken)
    {
        if (mail.Attachments.Count == 0)
            return [];

        var source = attachments
            ?? throw new MailSendException("A mail has attachments but no attachment source is registered.");
        var opened = new List<OutgoingAttachment>(mail.Attachments.Count);
        foreach (var file in mail.Attachments)
            opened.Add(await source.OpenAsync(file, mail.TenantId, cancellationToken).ConfigureAwait(false));

        return opened;
    }

    private async Task<string?> LanguageOfAsync(MailRecipient recipient, CancellationToken cancellationToken)
    {
        var resolver = languages.FirstOrDefault(l => l.RecipientKind == recipient.Kind);
        return resolver is null
            ? null
            : await resolver.GetLanguageAsync(recipient, cancellationToken).ConfigureAwait(false);
    }

    // On behalf of a user: From stays the app's address; the user is only the Reply-To.
    private static (SenderProfile From, SenderProfile? ReplyTo) SenderOf(MailSender sender, MailOptions settings)
    {
        var profile = sender.Profile == "system"
            ? settings.System!
            : settings.Profiles.TryGetValue(sender.Profile, out var named)
                ? named
                : throw new MailSendException($"Sender profile '{sender.Profile}' does not exist.");
        if (sender.User is { } user)
        {
            var name = user.DisplayName ?? user.Address;
            return (
                profile with { DisplayName = $"{name} via {settings.AppName}" },
                new SenderProfile(user.Address) { DisplayName = user.DisplayName });
        }

        return (profile, profile.ReplyTo is null ? null : new SenderProfile(profile.ReplyTo));
    }
}
