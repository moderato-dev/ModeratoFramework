using Azure.Core;
using Azure.Security.KeyVault.Secrets;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Moderato.Settings.AzureKeyVault;

/// <summary>Registers the Azure Key Vault secret store.</summary>
public static class AzureKeyVaultServiceCollectionExtensions
{
    /// <summary>Keeps the values of secret settings in Azure Key Vault: <see cref="AzureKeyVaultSecretStoreOptions"/>.
    /// The host's identity needs the role <c>Key Vault Secrets Officer</c>. Throws when the host has a store already.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Changes the options after binding.</param>
    public static IServiceCollection AddAzureKeyVaultSecretStore(
        this IServiceCollection services,
        Action<AzureKeyVaultSecretStoreOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<AzureKeyVaultSecretStoreOptions>().ValidateOnStart();
        services.AddSingleton<IConfigureOptions<AzureKeyVaultSecretStoreOptions>>(
            provider => new ConfigureNamedOptions<AzureKeyVaultSecretStoreOptions>(
                Options.DefaultName,
                options => Bind(
                    provider.GetRequiredService<IConfiguration>()
                        .GetSection(AzureKeyVaultSecretStoreOptions.SectionName),
                    options)));
        if (configure is not null)
            services.Configure(configure);

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<AzureKeyVaultSecretStoreOptions>>(
            new AzureKeyVaultSecretStoreOptionsValidator()));
        services.TryAddSingleton(TimeProvider.System);
        return services.AddSecretStore(provider =>
        {
            var options = provider.GetRequiredService<IOptions<AzureKeyVaultSecretStoreOptions>>().Value;
            return new AzureKeyVaultSecretStore(
                CreateClient(options, provider.GetService<TokenCredential>()),
                options.NamePrefix,
                provider.GetRequiredService<TimeProvider>());
        });
    }

    private static SecretClient CreateClient(
        AzureKeyVaultSecretStoreOptions options,
        TokenCredential? hostCredential)
    {
        var credential = options.Credential ?? hostCredential ?? throw new InvalidOperationException(
            $"Key Vault {options.VaultUri} needs a TokenCredential: set "
            + $"{nameof(AzureKeyVaultSecretStoreOptions)}.{nameof(AzureKeyVaultSecretStoreOptions.Credential)} or "
            + "register one in the host (e.g. a ManagedIdentityCredential from Azure.Identity).");

        // Short: a change of a setting waits for the vault inside its database transaction.
        var clientOptions = new SecretClientOptions();
        clientOptions.Retry.MaxRetries = 2;
        clientOptions.Retry.NetworkTimeout = TimeSpan.FromSeconds(10);
        return new SecretClient(options.VaultUri, credential, clientOptions);
    }

    // Bound by hand: Microsoft.Extensions.Configuration.Binder is not part of the base framework.
    private static void Bind(IConfigurationSection section, AzureKeyVaultSecretStoreOptions options)
    {
        if (section[nameof(options.VaultUri)] is { Length: > 0 } vaultUri)
            options.VaultUri = new Uri(vaultUri, UriKind.Absolute);

        if (section[nameof(options.NamePrefix)] is { Length: > 0 } namePrefix)
            options.NamePrefix = namePrefix;
    }
}
