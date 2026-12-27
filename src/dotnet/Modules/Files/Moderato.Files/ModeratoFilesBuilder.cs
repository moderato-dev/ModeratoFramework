using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Moderato.Files;

/// <summary>Configures the file storage of a host and its one adapter; see
/// <see cref="FilesHostApplicationBuilderExtensions.AddModeratoFiles"/>.</summary>
public sealed class ModeratoFilesBuilder
{
    private readonly IHostEnvironment _environment;

    internal ModeratoFilesBuilder(IServiceCollection services, IHostEnvironment environment)
    {
        Services = services;
        _environment = environment;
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

    /// <summary>Scans no upload: every file counts as clean. A choice that stays visible in the host's code.</summary>
    /// <exception cref="InvalidOperationException">A scanner is already chosen.</exception>
    public ModeratoFilesBuilder UseNoScanner() => UseScanner(_ => new NoFileScanner());

    /// <summary>For development and tests: only finds the EICAR test text, anywhere in a file.</summary>
    /// <param name="duration">How long a scan seems to take, to see that state in the app; default no time.</param>
    /// <exception cref="InvalidOperationException">The environment is not Development or Testing, or a scanner is
    /// already chosen.</exception>
    public ModeratoFilesBuilder UseDevScanner(TimeSpan duration = default)
    {
        if (!_environment.IsDevelopment() && !_environment.IsEnvironment("Testing"))
        {
            throw new InvalidOperationException(
                $"UseDevScanner() finds no real malware and is for Development and Testing, not for "
                + $"'{_environment.EnvironmentName}'. Choose a real scanner such as UseDefenderForStorage(), or "
                + "UseNoScanner().");
        }

        return UseScanner(provider => new DevFileScanner(duration, provider.GetRequiredService<TimeProvider>()));
    }

    /// <summary>Chooses the scanner of all uploads; for scanner adapters. One per host.</summary>
    /// <param name="create">Creates it, once.</param>
    /// <exception cref="InvalidOperationException">A scanner is already chosen.</exception>
    public ModeratoFilesBuilder UseScanner(Func<IServiceProvider, IFileScanner> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        if (Services.Any(service => service.ServiceType == typeof(IFileScanner)))
            throw new InvalidOperationException("This host already chose a file scanner; one scanner per host.");

        Services.AddSingleton(create);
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
