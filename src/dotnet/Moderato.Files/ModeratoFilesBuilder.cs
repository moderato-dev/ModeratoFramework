using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Files;

/// <summary>Configures the file storage of a host and its one adapter; see
/// <see cref="FilesHostApplicationBuilderExtensions.AddModeratoFiles"/>.</summary>
public sealed class ModeratoFilesBuilder
{
    internal ModeratoFilesBuilder(IServiceCollection services)
    {
        Services = services;
    }

    /// <summary>The host's services, for adapters.</summary>
    public IServiceCollection Services { get; }

    internal string? AdapterName { get; private set; }

    internal bool HasTenantIsolation { get; private set; }

    /// <summary>Changes the options after binding.</summary>
    /// <param name="configure">Changes the options.</param>
    public ModeratoFilesBuilder Configure(Action<FileStorageOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        Services.Configure(configure);
        return this;
    }

    /// <summary>Asks <typeparamref name="TIsolation"/> (scoped) per tenant: shared containers or its own.</summary>
    /// <typeparam name="TIsolation">Knows which tenants have their own database.</typeparam>
    public ModeratoFilesBuilder UseTenantIsolation<TIsolation>()
        where TIsolation : class, ITenantFileIsolation
    {
        Services.AddScoped<ITenantFileIsolation, TIsolation>();
        HasTenantIsolation = true;
        return this;
    }

    /// <summary>For adapter packages (<c>UseFileSystem</c>, <c>UseAzureBlob</c>, <c>UseS3</c>): registers the adapter's
    /// <see cref="IBlobStore"/>, a singleton. One adapter per host.</summary>
    /// <param name="name">The adapter name, for error messages.</param>
    /// <param name="register">Registers the adapter's services.</param>
    /// <exception cref="InvalidOperationException">An adapter is already chosen.</exception>
    public ModeratoFilesBuilder UseAdapter(string name, Action<IServiceCollection> register)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(register);
        if (AdapterName is not null)
        {
            throw new InvalidOperationException(
                $"This host already uses file adapter '{AdapterName}'; one adapter per host, not also '{name}'.");
        }

        AdapterName = name;
        register(Services);
        return this;
    }
}
