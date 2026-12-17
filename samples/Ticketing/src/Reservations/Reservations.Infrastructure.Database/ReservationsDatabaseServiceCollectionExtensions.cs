using Reservations.Application.DiscountCodes.FindDiscountCodes;
using Reservations.Application.DiscountCodes.GetDiscountCode;
using Reservations.Application.Orders.FindOrders;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared;
using Reservations.Infrastructure.Database.DiscountCodes;
using Reservations.Infrastructure.Database.Orders;
using Reservations.Infrastructure.Database.Seatings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.MultiTenancy;

namespace Reservations.Infrastructure.Database;

/// <summary>Registers the module's database: explicit, no scanning.</summary>
public static class ReservationsDatabaseServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="ReservationsDbContext"/> on connection string <see cref="ReservationsNames.ConnectionStringName"/>
    /// (else <c>Default</c>) with tenant isolation and the module's idempotency store (committed with the use case), the
    /// repositories and the read stores. The outbox and auditing are added through the module's messaging builder.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configuration">The configuration with the connection string.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddReservationsDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Read when the first DbContext is built, not now: build-time OpenAPI generation runs Program without connection strings.
        services.AddDbContext<ReservationsDbContext>(options => options
            .UseSqlServer(configuration.GetConnectionString(ReservationsNames.ConnectionStringName)
                ?? configuration.GetConnectionString("Default")
                ?? throw new InvalidOperationException($"Connection string '{ReservationsNames.ConnectionStringName}' (or 'Default') is missing."))
            .UseTenantIsolation());
        services.AddEntityFrameworkIdempotency<ReservationsDbContext>(ReservationsNames.Module);
        services.AddScoped<ISeatingRepository, SeatingRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IDiscountCodeRepository, DiscountCodeRepository>();
        services.AddScoped<IOrderReadStore, OrderReadStore>();
        services.AddScoped<IDiscountCodeReadStore, DiscountCodeReadStore>();
        services.AddScoped<IDiscountCodeRedemptionReadStore, DiscountCodeRedemptionReadStore>();
        return services;
    }
}
