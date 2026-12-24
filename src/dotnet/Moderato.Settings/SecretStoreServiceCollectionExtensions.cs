using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Settings;

/// <summary>Registers the secret store of the host.</summary>
public static class SecretStoreServiceCollectionExtensions
{
    /// <summary>Uses <paramref name="store"/> for the values of all secret settings. The adapters call it; an app calls
    /// it for its own <see cref="ISecretStore"/>.</summary>
    /// <param name="services">The services.</param>
    /// <param name="store">Creates the store, once.</param>
    /// <exception cref="InvalidOperationException">The host already has a secret store.</exception>
    public static IServiceCollection AddSecretStore(
        this IServiceCollection services,
        Func<IServiceProvider, ISecretStore> store)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(store);
        if (services.Any(service => service.ServiceType == typeof(ISecretStore)))
            throw new InvalidOperationException("The host already has a secret store: choose one.");

        return services.AddSingleton(store);
    }
}
