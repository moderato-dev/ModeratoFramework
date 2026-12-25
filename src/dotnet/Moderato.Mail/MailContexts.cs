using Moderato.Mail.Abstractions;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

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
        ITenantLinks? tenantLinks,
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
                await LinkAsync("/").ConfigureAwait(false),
                await LinkAsync(settings.SignInPath).ConfigureAwait(false),
                await LinkAsync(settings.AccountPath).ConfigureAwait(false),
                settings.NotificationPreferencesPath is { } preferences
                    ? await LinkAsync(preferences).ConfigureAwait(false)
                    : null),
            request.SendDate,
            new MailSenderContext(request.SenderProfile, request.From.DisplayName, request.From.Address))
        {
            Kind = request.Kind,
            TenantId = request.TenantId,
        };

        // A path of the app gets the tenant; a whole address in the settings stays as it is.
        async ValueTask<Uri> LinkAsync(string path) =>
            request.TenantId is { } id && tenantLinks is not null && path.StartsWith('/', StringComparison.Ordinal)
                ? await tenantLinks.UriOfAsync(TenantId.From(id), baseUrl, path, cancellationToken)
                    .ConfigureAwait(false)
                : new Uri(baseUrl, path);
    }
}
