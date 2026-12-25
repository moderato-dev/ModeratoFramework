using System.Diagnostics.Metrics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Context;
using Moderato.Files;
using Moderato.Files.Abstractions;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Modularity;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.EntityFrameworkCore.Files;

/// <summary>Registers the files of a module, from its messaging registration: which module has files, and which module
/// keeps their records.</summary>
public static class EntityFrameworkFiles
{
    /// <summary>Gives the module its keyed <see cref="IFiles"/> and <see cref="IFileUploads"/>. It also needs
    /// <c>UseEntityFrameworkOutbox</c> and <c>UseEntityFrameworkAuditing</c>; the module that keeps the records, itself
    /// unless <see cref="ModuleFilesBuilder.StoredIn"/> says otherwise, calls
    /// <see cref="HostEntityFrameworkFiles"/>.</summary>
    public static ModuleMessagingBuilder UseEntityFrameworkFiles<TDbContext>(
        this ModuleMessagingBuilder builder,
        Action<ModuleFilesBuilder> configure)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);
        var module = builder.Module;
        var files = new ModuleFilesBuilder(module);
        configure(files);
        var use = files.Build();
        var services = builder.Services;
        if (services.Any(d => d.ImplementationInstance is FilesUse other && other.Module == module))
            throw new InvalidOperationException($"The files of module '{module}' are registered twice.");

        builder.PublishesAs<ModuleFilePickedUp<TDbContext>>(FilePickedUp.MessageTypeOf(module));
        builder.PublishesAs<ModuleFilesRemoved<TDbContext>>(FilesRemoved.MessageTypeOf(module));
        AddShared(services);
        services.AddSingleton(use);
        services.AddKeyedScoped<IFiles>(module, (provider, _) => new ModuleFiles<TDbContext>(
            use,
            provider.GetRequiredKeyedService<FileRecords>(use.StoredIn),
            provider.GetRequiredKeyedService<IOutbox>(module),
            provider.GetRequiredService<IFileStorage>(),
            provider.GetRequiredService<ICurrentUser>(),
            RecorderOf(provider, module),
            provider.GetRequiredService<IAuditPolicy>(),
            Logger<IFiles>(provider)));
        services.AddKeyedScoped<IFileUploads>(module, (provider, _) => new FileUploads(
            use,
            provider.GetRequiredKeyedService<FileRecords>(use.StoredIn),
            provider.GetRequiredService<IFileStorage>(),
            provider.GetRequiredService<ICurrentUser>(),
            provider.GetRequiredService<IOptions<FileUploadOptions>>(),
            provider.GetRequiredService<FileScanSignal>(),
            provider.GetRequiredService<TimeProvider>()));
        services.ConfigureDbContext<TDbContext>((provider, options) =>
            options.AddInterceptors(new OwnerDeletionInterceptor<TDbContext>(use, provider)));
        return builder;
    }

    /// <summary>Keeps the file records of <paramref name="usedBy"/> in this module's DbContext: map the table with
    /// <see cref="FilesModelBuilderExtensions.ApplyModeratoFiles"/> and run <see cref="IFileCleanup"/> from a recurring
    /// job. This host then also scans the uploads (<see cref="FileUploadOptions.IsScanningEnabled"/>). No module
    /// listed = only its own files.</summary>
    public static ModuleMessagingBuilder HostEntityFrameworkFiles<TDbContext>(
        this ModuleMessagingBuilder builder,
        params IEnumerable<string> usedBy)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(usedBy);
        var module = builder.Module;
        string[] modules = [.. usedBy];
        if (modules.Length == 0)
            modules = [module];

        foreach (var user in modules)
        {
            if (!ModuleName.IsValid(user))
            {
                throw new ArgumentException(
                    $"'{user}' is not a module name ({ModuleName.Pattern}).",
                    nameof(usedBy));
            }

            builder.SubscribesAs<FilePickedUp, PickUpFile<TDbContext>>(FilePickedUp.MessageTypeOf(user));
            builder.SubscribesAs<FilesRemoved, DeleteRemovedFiles<TDbContext>>(FilesRemoved.MessageTypeOf(user));
        }

        var services = builder.Services;
        AddShared(services);
        services.AddSingleton(new FilesHost(module, modules.ToHashSet(StringComparer.Ordinal)));
        services.AddSingleton(new FilesHostOf<TDbContext>(module));
        services.AddKeyedScoped(module, (provider, _) => new FileRecords(
            module,
            provider.GetRequiredService<TDbContext>(),
            RecorderOf(provider, module),
            provider.GetService<ITenantContext>()));
        services.AddKeyedScoped(module, (provider, _) => new TenantFileCleanup(
            provider.GetRequiredKeyedService<FileRecords>(module),
            provider.GetServices<FilesUse>(),
            provider.GetRequiredService<IFileStorage>(),
            provider.GetRequiredService<IOptions<FileUploadOptions>>(),
            provider.GetRequiredService<TimeProvider>(),
            Logger<IFileCleanup>(provider)));
        services.AddKeyedScoped(module, (provider, _) => new TenantFileScan(
            provider.GetRequiredKeyedService<FileRecords>(module),
            provider.GetRequiredService<IFileStorage>(),
            provider.GetRequiredService<IFileScanner>(),
            provider.GetRequiredService<FilesMetrics>(),
            provider.GetRequiredService<TimeProvider>(),
            Logger<IFileScanner>(provider)));
        services.TryAddSingleton(provider => new FilesMetrics(provider.GetService<IMeterFactory>()));
        services.TryAddSingleton(provider => new FileScans(
            provider.GetServices<FilesHost>(),
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddHostedService<FileScanService>();
        services.AddKeyedScoped<IFileCleanup>(module, (provider, _) => new FileCleanup(
            module,
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetService<ITenantCatalog>()));
        return builder;
    }

    private static void AddShared(IServiceCollection services)
    {
        services.AddModeratoContext();
        services.Configure<ModeratoLocalizationOptions>(
            options => options.AddFrameworkResources(
                typeof(EntityFrameworkFiles).Assembly,
                FileErrorMessages.GetParameters));
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<FileScanSignal>();
        services.AddOptions<FileUploadOptions>().ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IConfigureOptions<FileUploadOptions>, FileUploadOptionsSetup>(
                provider => new FileUploadOptionsSetup(provider.GetRequiredService<IConfiguration>())));
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<FileUploadOptions>, FileUploadOptionsValidator>(
                provider => new FileUploadOptionsValidator(
                    provider.GetServices<FilesUse>(),
                    provider.GetServices<FilesHost>(),
                    provider.GetRequiredService<IOptions<FileStorageOptions>>(),
                    provider.GetService<IFileScanner>())));
    }

    private static IAuditRecorder RecorderOf(IServiceProvider provider, string module) =>
        provider.GetKeyedService<IAuditRecorder>(module) ?? throw new InvalidOperationException(
            $"Files are audited: add UseEntityFrameworkAuditing<TDbContext>(...) to the messaging of '{module}'.");

    private static ILogger Logger<T>(IServiceProvider provider) =>
        (provider.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance).CreateLogger<T>();
}
