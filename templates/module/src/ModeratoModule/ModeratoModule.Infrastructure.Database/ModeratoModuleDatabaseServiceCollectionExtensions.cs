using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.MultiTenancy;
using ModeratoModule.Domain.Shared;

namespace ModeratoModule.Infrastructure.Database;

/// <summary>Registers the module's database: explicit, no scanning.</summary>
public static class ModeratoModuleDatabaseServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="ModeratoModuleDbContext"/> on connection string
    /// <see cref="ModeratoModuleNames.ConnectionStringName"/> (else <c>Default</c>) with tenant isolation and the
    /// module's idempotency store (committed with the use case). Repositories and read stores are added here, one line
    /// each. The outbox and auditing are added through the module's messaging builder.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configuration">The configuration with the connection string.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoModuleDatabase(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Read when the first DbContext is built, not now: build-time OpenAPI generation runs Program without
        // connection strings.
        services.AddDbContext<ModeratoModuleDbContext>(options => options
            .UseSqlServer(configuration.GetConnectionString(ModeratoModuleNames.ConnectionStringName)
                ?? configuration.GetConnectionString("Default")
                ?? throw new InvalidOperationException(
                    $"Connection string '{ModeratoModuleNames.ConnectionStringName}' (or 'Default') is missing."))
            .UseTenantIsolation());
        services.AddEntityFrameworkIdempotency<ModeratoModuleDbContext>(ModeratoModuleNames.Module);
        return services;
    }
}
