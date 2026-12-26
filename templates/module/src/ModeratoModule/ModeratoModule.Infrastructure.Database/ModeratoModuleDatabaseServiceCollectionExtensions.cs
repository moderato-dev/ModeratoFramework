using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Idempotency.EntityFrameworkCore;
//#if (!singleTenant)
using Moderato.MultiTenancy.EntityFrameworkCore;
//#endif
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
//#if (singleTenant)
                    + $"'{ModeratoModuleNames.DefaultConnectionStringName}') is missing.")));
//#else
                    + $"'{ModeratoModuleNames.DefaultConnectionStringName}') is missing."))
            .UseTenantIsolation());
//#endif
        services.AddEntityFrameworkIdempotency<ModeratoModuleDbContext>(ModeratoModuleNames.Module);
        return services;
    }
}
