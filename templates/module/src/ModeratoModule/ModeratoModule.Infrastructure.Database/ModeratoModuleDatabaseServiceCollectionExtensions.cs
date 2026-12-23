using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.MultiTenancy;
using ModeratoModule.Domain.Shared;

namespace ModeratoModule.Infrastructure.Database;

public static class ModeratoModuleDatabaseServiceCollectionExtensions
{
    public static IServiceCollection AddModeratoModuleDatabase(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Read when the first DbContext is built, not now: build-time OpenAPI generation runs Program without
        // connection strings.
        services.AddDbContext<ModeratoModuleDbContext>(options => options
            .UseSqlServer(configuration.GetConnectionString(ModeratoModuleNames.ConnectionStringName)
                ?? configuration.GetConnectionString(ModeratoModuleNames.DefaultConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"Connection string '{ModeratoModuleNames.ConnectionStringName}' (or "
                    + $"'{ModeratoModuleNames.DefaultConnectionStringName}') is missing."))
            .UseTenantIsolation());
        services.AddEntityFrameworkIdempotency<ModeratoModuleDbContext>(ModeratoModuleNames.Module);
        return services;
    }
}
