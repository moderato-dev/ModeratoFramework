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
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.MultiTenancy;

namespace Catalog.Infrastructure.Database;

/// <summary>Registers the module's database: explicit, no scanning.</summary>
public static class CatalogDatabaseServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="CatalogDbContext"/> on connection string <see cref="CatalogNames.ConnectionStringName"/>
    /// (else <c>Default</c>) with tenant isolation and the module's idempotency store (committed with the use case),
    /// the repositories and the read stores. The outbox and auditing are added through the module's messaging builder.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configuration">The configuration with the connection string.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddCatalogDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Read when the first DbContext is built, not now: build-time OpenAPI generation runs Program without
        // connection strings.
        services.AddDbContext<CatalogDbContext>(options => options
            .UseSqlServer(configuration.GetConnectionString(CatalogNames.ConnectionStringName)
                ?? configuration.GetConnectionString("Default")
                ?? throw new InvalidOperationException(
                    $"Connection string '{CatalogNames.ConnectionStringName}' (or 'Default') is missing."))
            .UseTenantIsolation());
        services.AddEntityFrameworkIdempotency<CatalogDbContext>(CatalogNames.Module);
        services.AddScoped<IHallRepository, HallRepository>();
        services.AddScoped<IPerformanceRepository, PerformanceRepository>();
        services.AddScoped<IHallReadStore, HallReadStore>();
        services.AddScoped<IPerformanceReadStore, PerformanceReadStore>();
        return services;
    }
}
