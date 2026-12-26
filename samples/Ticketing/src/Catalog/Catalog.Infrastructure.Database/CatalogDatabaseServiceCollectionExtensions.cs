using Catalog.Application.Halls;
using Catalog.Application.Performances;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared;
using Catalog.Infrastructure.Database.Halls;
using Catalog.Infrastructure.Database.Performances;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Idempotency.EntityFrameworkCore;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.Units.EntityFrameworkCore;

namespace Catalog.Infrastructure.Database;

public static class CatalogDatabaseServiceCollectionExtensions
{
    public static IServiceCollection AddCatalogDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Read when the first DbContext is built, not now: build-time OpenAPI generation runs Program without
        // connection strings.
        services.AddDbContext<CatalogDbContext>(options => options
            .UseSqlServer(configuration.GetConnectionString(CatalogNames.ConnectionStringName)
                ?? configuration.GetConnectionString(CatalogNames.DefaultConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"Connection string '{CatalogNames.ConnectionStringName}' (or "
                    + $"'{CatalogNames.DefaultConnectionStringName}') is missing."))
            .UseTenantIsolation().UseUnitIsolation());
        services.AddUnitTree<CatalogDbContext>(units => units.ReserveOldSlugs());
        services.AddEntityFrameworkIdempotency<CatalogDbContext>(CatalogNames.Module);
        services.AddScoped<IHallRepository, HallRepository>();
        services.AddScoped<IPerformanceRepository, PerformanceRepository>();
        services.AddScoped<IHallReadStore, HallReadStore>();
        services.AddScoped<IPerformanceReadStore, PerformanceReadStore>();
        return services;
    }
}
