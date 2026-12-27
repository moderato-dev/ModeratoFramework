using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore;
using Moderato.Idempotency.EntityFrameworkCore;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Reservations.Application.DiscountCodes;
using Reservations.Application.Orders;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared;
using Reservations.Infrastructure.Database.DiscountCodes;
using Reservations.Infrastructure.Database.Orders;
using Reservations.Infrastructure.Database.Seatings;

namespace Reservations.Infrastructure.Database;

public static class ReservationsDatabaseServiceCollectionExtensions
{
    public static IServiceCollection AddReservationsDatabase(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddModuleDbContext<ReservationsDbContext>(
            configuration,
            ReservationsNames.Module,
            options => options.UseTenantIsolation());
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
