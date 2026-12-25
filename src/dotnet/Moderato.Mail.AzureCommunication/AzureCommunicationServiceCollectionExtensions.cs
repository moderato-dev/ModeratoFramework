using Azure.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.AzureCommunication;

/// <summary>Chooses Azure Communication Services as the mail provider.</summary>
public static class AzureCommunicationServiceCollectionExtensions
{
    /// <summary>Sends mail through Azure Communication Services; see <see cref="AzureCommunicationOptions"/>.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The app configuration.</param>
    /// <param name="configure">Changes the options after binding.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddModeratoMailAzureCommunication(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<AzureCommunicationOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        var options = services.AddOptions<AzureCommunicationOptions>()
            .Configure(o => Bind(configuration.GetSection(AzureCommunicationOptions.SectionName), o))
            .ValidateOnStart();
        if (configure is not null)
            options.Configure(configure);

        services.TryAddEnumerable(ServiceDescriptor.Singleton<
            IValidateOptions<AzureCommunicationOptions>,
            AzureCommunicationOptionsValidator>());
        services.AddSingleton<IMailTransport>(provider => new AzureCommunicationMailTransport(
            provider.GetRequiredService<IOptions<AzureCommunicationOptions>>(),
            provider.GetService<TokenCredential>()));
        return services;
    }

    private static void Bind(IConfigurationSection section, AzureCommunicationOptions options)
    {
        if (section[nameof(options.Endpoint)] is { Length: > 0 } endpoint)
            options.Endpoint = new Uri(endpoint, UriKind.RelativeOrAbsolute);

        options.ConnectionString = section[nameof(options.ConnectionString)] ?? options.ConnectionString;
    }
}
