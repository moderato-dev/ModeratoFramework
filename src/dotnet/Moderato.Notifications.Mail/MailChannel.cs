using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;
using Moderato.Messaging;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Mail;

/// <summary>Mail as a notification channel: queues the mail in the outbox of the configured module, and sends the
/// summary mails.</summary>
public sealed class MailChannel(
    IServiceProvider services,
    INotificationMailAddresses addresses,
    NotificationTypes types,
    INotificationPolicy policy,
    INotificationTranslator translator,
    IOptions<NotificationMailOptions> options
) : INotificationChannel,
    INotificationDigestSender
{
    /// <inheritdoc />
    public string Key => NotificationChannels.Mail;

    /// <inheritdoc />
    public string NameKey => "notifications.channels.mail";

    /// <inheritdoc />
    public async Task SendAsync(NotificationDelivery delivery, CancellationToken cancellationToken)
    {
        if (await addresses.FindAsync(delivery.UserId, delivery.TenantId, cancellationToken) is not { } recipient)
            return;

        var titles = delivery.Actions.Select(a => a.Title).ToList();
        var builder = Mail().To(recipient).InLanguage(delivery.Language).InTenant(delivery.TenantId);
        if (await IsRequiredAsync(delivery, cancellationToken))
            builder.UseTemplate(new RequiredNotificationMail(delivery.Id, delivery.Title, delivery.Body, titles)
            {
                PreferencesTitle = PreferencesTitle(delivery.Language),
            });
        else
            builder.WithUnsubscribeTopic(delivery.TypeKey)
                .UseTemplate(new NotificationMail(delivery.Id, delivery.Title, delivery.Body, titles)
                {
                    PreferencesTitle = PreferencesTitle(delivery.Language),
                });

        builder.Queue();
    }

    /// <inheritdoc />
    public Task CommitAsync(CancellationToken cancellationToken) =>
        services.GetRequiredKeyedService<IOutboxUnitOfWork>(options.Value.Module).SaveAsync(cancellationToken);

    /// <inheritdoc />
    public async Task SendAsync(NotificationDigest digest, CancellationToken cancellationToken)
    {
        var deliveries = digest.Groups.SelectMany(g => g).OrderBy(d => d.CreatedAt).ToList();
        if (deliveries.Count == 0
            || await addresses.FindAsync(digest.UserId, digest.TenantId, cancellationToken) is not { } recipient)
            return;

        var subject = translator.Translate(
            NotificationText.Of("notifications.mail.digest-subject", ("count", deliveries.Count.ToString(
                System.Globalization.CultureInfo.InvariantCulture))),
            digest.Language);
        Mail().To(recipient).InLanguage(digest.Language).InTenant(digest.TenantId)
            .UseTemplate(new NotificationDigestMail(
                subject, [.. deliveries.Select(d => new NotificationDigestEntry(d.Id, d.Title, d.Body))])
            {
                PreferencesTitle = PreferencesTitle(digest.Language),
            })
            .Queue();
        // Now: the runner removes the waiting items after this.
        await CommitAsync(cancellationToken);
    }

    private string PreferencesTitle(string language) =>
        translator.Translate(NotificationText.Of("notifications.mail.preferences"), language);

    private IMail Mail() => services.GetRequiredKeyedService<IMail>(options.Value.Module);

    private async Task<bool> IsRequiredAsync(NotificationDelivery delivery, CancellationToken cancellationToken)
    {
        var limits = await policy.GetAsync(delivery.TypeKey, delivery.TenantId, cancellationToken);
        return limits.IsRequired ?? types.Find(delivery.TypeKey)?.IsRequired ?? false;
    }
}
