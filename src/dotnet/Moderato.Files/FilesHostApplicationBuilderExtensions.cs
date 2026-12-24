using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Files;

/// <summary>Adds file storage to a host.</summary>
public static class FilesHostApplicationBuilderExtensions
{
    /// <summary>Adds <see cref="IFileStorage"/> with one adapter, configured in
    /// <see cref="FileStorageOptions.SectionName"/>. Checks or creates the containers before the host starts.</summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Chooses the adapter and, for uploads, the scanner: <see cref="ModeratoFilesBuilder"/>.</param>
    /// <exception cref="InvalidOperationException">No adapter, more than one, or added twice.</exception>
    public static IHostApplicationBuilder AddModeratoFiles(
        this IHostApplicationBuilder builder,
        Action<ModeratoFilesBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);
        var services = builder.Services;
        if (services.Any(d => d.ServiceType == typeof(IFileStorage)))
            throw new InvalidOperationException("AddModeratoFiles is called twice; call it once, in the host.");

        services.AddOptions<FileStorageOptions>()
            .Configure(options => Bind(builder.Configuration.GetSection(FileStorageOptions.SectionName), options))
            .ValidateOnStart();
        var files = new ModeratoFilesBuilder(services, builder.Environment);
        configure(files);
        if (files.AdapterName is null)
        {
            throw new InvalidOperationException(
                "No file adapter: call UseFileSystem(), UseAzureBlob() or UseS3() in AddModeratoFiles.");
        }

        services.AddSingleton<IValidateOptions<FileStorageOptions>>(
            new FileStorageOptionsValidator(files.HasTenantIsolation));
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<ITenantFileIsolation, SharedTenantContainers>();
        services.AddScoped(provider => new FileContainers(
            provider.GetRequiredService<IBlobStore>(),
            provider.GetRequiredService<IOptions<FileStorageOptions>>(),
            provider.GetRequiredService<ITenantFileIsolation>(),
            provider.GetService<ITenantCatalog>()));
        services.AddScoped<IFileContainers>(provider => provider.GetRequiredService<FileContainers>());
        services.AddScoped<IFileStorage>(provider => new FileStorage(
            provider.GetRequiredService<IBlobStore>(),
            provider.GetRequiredService<FileContainers>(),
            provider.GetRequiredService<IOptions<FileStorageOptions>>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetService<ITenantContext>(),
            provider.GetService<IFileScanner>()));
        services.AddHostedService(provider => new FileContainersStartup(
            provider.GetRequiredService<IServiceScopeFactory>()));
        return builder;
    }

    // Bound by hand: Microsoft.Extensions.Configuration.Binder is not part of the base framework.
    private static void Bind(IConfigurationSection section, FileStorageOptions options)
    {
        options.ContainerCreation =
            ReadEnum<ContainerCreation>(section, nameof(options.ContainerCreation)) ?? options.ContainerCreation;
        if (section[nameof(options.DownloadLinkLifetime)] is { Length: > 0 } lifetime)
            options.DownloadLinkLifetime = TimeSpan.Parse(lifetime, CultureInfo.InvariantCulture);

        foreach (var container in section.GetSection(nameof(options.Containers)).GetChildren())
        {
            options.Containers[container.Key] = new FileContainerOptions
            {
                Delivery = ReadEnum<FileDelivery>(container, nameof(FileContainerOptions.Delivery)),
                StorageName = container[nameof(FileContainerOptions.StorageName)],
                Account = container[nameof(FileContainerOptions.Account)],
            };
        }
    }

    private static TEnum? ReadEnum<TEnum>(IConfigurationSection section, string key)
        where TEnum : struct, Enum
    {
        if (section[key] is not { Length: > 0 } text)
            return null;

        return Enum.TryParse<TEnum>(text, ignoreCase: true, out var value)
            ? value
            : throw new InvalidOperationException(
                $"{section.Path}:{key} is '{text}'; use {string.Join(" or ", Enum.GetNames<TEnum>())}.");
    }
}
