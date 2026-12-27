using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Moderato.EntityFrameworkCore;

/// <summary>Adds clean-up of a table to the clean-up of a module's framework tables.</summary>
public static class ModuleTablesServiceCollectionExtensions
{
    /// <summary>Runs <paramref name="clean"/> every <see cref="ModuleTablesOptions.CleanupInterval"/> on the module's
    /// DbContext, without a tenant, on every instance of the host. The outbox and the idempotency store call it for
    /// their own tables; a failure is logged and tried again at the next run.</summary>
    public static IServiceCollection AddModuleTableCleanup<TDbContext>(
        this IServiceCollection services,
        Func<TDbContext, ModuleTablesOptions, DateTimeOffset, CancellationToken, Task> clean)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(clean);

        services.AddLogging();
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<ModuleTablesOptions>().Configure<IConfiguration>(Bind).ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<ModuleTablesOptions>>(new ModuleTablesOptionsValidator()));
        services.AddSingleton(new ModuleTableCleanup<TDbContext>(clean));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, ModuleTablesCleanup<TDbContext>>());
        return services;
    }

    // Bound by hand: Microsoft.Extensions.Configuration.Binder is not part of the base framework.
    private static void Bind(ModuleTablesOptions options, IConfiguration configuration)
    {
        var section = configuration.GetSection(ModuleTablesOptions.Section);
        options.InboxRetention = Read(section, nameof(options.InboxRetention)) ?? options.InboxRetention;
        options.CleanupInterval = Read(section, nameof(options.CleanupInterval)) ?? options.CleanupInterval;
    }

    private static TimeSpan? Read(IConfigurationSection section, string key) =>
        section[key] is { Length: > 0 } text ? TimeSpan.Parse(text, CultureInfo.InvariantCulture) : null;
}
