using Moderato.Mail.Abstractions;

namespace Moderato.Mail;

internal sealed record MailContextRequest(
    MailRecipient Recipient,
    string Language,
    string SenderProfile,
    SenderProfile From,
    Guid? TenantId,
    MailKind Kind,
    DateTimeOffset SendDate
);

// The context variables of a mail that is sent and of its preview.
internal static class MailContexts
{
    public static async Task<MailContext> CreateAsync(
        MailContextRequest request,
        MailOptions settings,
        IMailTenantSource? tenants,
        CancellationToken cancellationToken)
    {
        var baseUrl = settings.AppUrl!;
        var tenant = request.TenantId is { } tenantId && tenants is not null
            ? await tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false)
            : null;
        return new MailContext(
            new MailApp(settings.AppName, baseUrl),
            tenant,
            new MailRecipientContext(
                request.Recipient.DisplayName ?? request.Recipient.Address,
                request.Language,
                request.Recipient.TimeZone ?? settings.DefaultTimeZone),
            new MailLinks(
                new Uri(baseUrl, settings.SignInPath),
                new Uri(baseUrl, settings.AccountPath),
                new Uri(baseUrl, settings.NotificationPreferencesPath)),
            request.SendDate,
            new MailSenderContext(request.SenderProfile, request.From.DisplayName, request.From.Address))
        {
            Kind = request.Kind,
            TenantId = request.TenantId,
        };
    }
}
