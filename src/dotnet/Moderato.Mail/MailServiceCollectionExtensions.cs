using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail;

/// <summary>Registers the sending side of mail (ADR-0070).</summary>
public static class MailServiceCollectionExtensions
{
    /// <summary>Adds sending and validated options; a provider package adds the transport.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The app configuration, with the section <c>Moderato:Mail</c>.</param>
    /// <param name="configure">Sets the options in code, after the section.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddModeratoMail(
        this IServiceCollection services,
        IConfiguration? configuration = null,
        Action<MailOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var options = services.AddOptions<MailOptions>().ValidateOnStart();
        if (configuration is not null)
            options.Configure(o => MailOptionsBinding.Bind(configuration.GetSection(MailOptions.SectionName), o));

        if (configure is not null)
            options.Configure(configure);

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<MailOptions>, MailOptionsValidator>());
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IMailThrottle, MailThrottle>();
        services.TryAddSingleton<IMailRenderer, CodeMailRenderer>();
        services.TryAddSingleton(provider => new MailTemplates(provider.GetServices<MailTemplateRegistration>()));
        services.TryAddSingleton<MailUnsubscribeTokens>();
        services.TryAddSingleton<IMailAttachmentSource, FilesMailAttachmentSource>();
        services.TryAddScoped<MailDelivery>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, MailTransportCheck>());
        return services;
    }

    /// <summary>Registers a mail type, so a waiting mail of it can be read again when it is sent. Every module
    /// registers its own.</summary>
    /// <typeparam name="TTemplate">The mail type.</typeparam>
    /// <param name="services">The host's services.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddMailTemplate<TTemplate>(this IServiceCollection services)
        where TTemplate : class, IMailTemplate<TTemplate>
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(
            new MailTemplateRegistration(
                TTemplate.Name,
                typeof(TTemplate),
                TTemplate.LatestSendTime,
                TTemplate.Kind,
                TTemplate.IsRequired,
                TTemplate.Description,
                TTemplate.Sample));
        return services;
    }
}
