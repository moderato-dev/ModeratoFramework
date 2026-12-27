using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.Localization;
using Moderato.Mail;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Mail;

/// <summary>Registers the mail channel.</summary>
public static class NotificationMailServiceCollectionExtensions
{
    /// <summary>Adds the mail channel and the summary mails, and the three mail types. Needs
    /// <see cref="INotificationMailAddresses"/>, <c>AddModeratoNotifications</c> and the mail module.</summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Sets <see cref="NotificationMailOptions"/>.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddModeratoNotificationMail(
        this IServiceCollection services, Action<NotificationMailOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var options = services.AddOptions<NotificationMailOptions>().ValidateOnStart();
        if (configure is not null)
            options.Configure(configure);

        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<NotificationMailOptions>, NotificationMailOptionsValidator>());
        services.Configure<ModeratoLocalizationOptions>(
            localization => localization.AddFrameworkResources(typeof(MailChannel).Assembly));
        services.AddMailTemplate<NotificationMail>()
            .AddMailTemplate<RequiredNotificationMail>()
            .AddMailTemplate<NotificationDigestMail>();
        services.TryAddScoped<IMailUnsubscribeHandler, NotificationMailUnsubscribe>();
        services.TryAddScoped<MailChannel>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<INotificationChannel, MailChannel>(
            provider => provider.GetRequiredService<MailChannel>()));
        services.Replace(ServiceDescriptor.Scoped<INotificationDigestSender>(
            provider => provider.GetRequiredService<MailChannel>()));
        return services;
    }
}
