using System.Globalization;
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
        options.Port = Read<int>(section, nameof(options.Port)) ?? options.Port;
        options.Security = ReadEnum<SecureSocketOptions>(section, nameof(options.Security)) ?? options.Security;
        options.UserName = section[nameof(options.UserName)] ?? options.UserName;
        options.Password = section[nameof(options.Password)] ?? options.Password;
        options.IsDevCatcher = Read<bool>(section, nameof(options.IsDevCatcher)) ?? options.IsDevCatcher;
    }

    private static T? Read<T>(IConfigurationSection section, string key)
        where T : struct, IParsable<T>
    {
        if (section[key] is not { Length: > 0 } text)
            return null;

        return T.TryParse(text, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidOperationException($"{section.Path}:{key} is '{text}'; use a valid {typeof(T).Name}.");
    }

    private static TEnum? ReadEnum<TEnum>(IConfigurationSection section, string key)
        where TEnum : struct, Enum
    {
        if (section[key] is not { Length: > 0 } text)
            return null;

        return Enum.TryParse<TEnum>(text, ignoreCase: true, out var value) && Enum.IsDefined(value)
            ? value
            : throw new InvalidOperationException(
                $"{section.Path}:{key} is '{text}'; use {string.Join(" or ", Enum.GetNames<TEnum>())}.");
    }
}
