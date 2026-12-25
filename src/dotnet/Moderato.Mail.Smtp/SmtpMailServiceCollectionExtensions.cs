using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Smtp;

/// <summary>Chooses SMTP as the mail provider.</summary>
public static class SmtpMailServiceCollectionExtensions
{
    /// <summary>Sends mail over SMTP; options bind from <see cref="SmtpOptions.SectionName"/>.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The app configuration.</param>
    /// <param name="configure">Changes the options after binding.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddModeratoMailSmtp(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<SmtpOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        var options = services.AddOptions<SmtpOptions>()
            .Configure(o => Bind(configuration.GetSection(SmtpOptions.SectionName), o))
            .ValidateOnStart();
        if (configure is not null)
            options.Configure(configure);

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<SmtpOptions>, SmtpOptionsValidator>());
        services.AddSingleton<IMailTransport, SmtpMailTransport>();
        return services;
    }

    private static void Bind(IConfigurationSection section, SmtpOptions options)
    {
        options.Host = section[nameof(options.Host)] ?? options.Host;
        if (int.TryParse(section[nameof(options.Port)], out var port))
            options.Port = port;

        if (Enum.TryParse<SecureSocketOptions>(section[nameof(options.Security)], true, out var security))
            options.Security = security;

        options.UserName = section[nameof(options.UserName)] ?? options.UserName;
        options.Password = section[nameof(options.Password)] ?? options.Password;
        if (bool.TryParse(section[nameof(options.IsDevCatcher)], out var catcher))
            options.IsDevCatcher = catcher;
    }
}
