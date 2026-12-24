using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Payments.Application.Payments;
using Payments.Domain.Payments;
using Payments.Domain.Shared;
using Payments.Infrastructure.Database.Payments;

namespace Payments.Infrastructure.Database;

public static class PaymentsDatabaseServiceCollectionExtensions
{
    public static IServiceCollection AddPaymentsDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Read when the first DbContext is built, not now: build-time OpenAPI generation runs Program without
        // connection strings.
        services.AddDbContext<PaymentsDbContext>(options => options
            .UseSqlServer(configuration.GetConnectionString(PaymentsNames.ConnectionStringName)
                ?? configuration.GetConnectionString(PaymentsNames.DefaultConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"Connection string '{PaymentsNames.ConnectionStringName}' (or "
                    + $"'{PaymentsNames.DefaultConnectionStringName}') is missing."))
            .UseTenantIsolation());
        services.AddEntityFrameworkIdempotency<PaymentsDbContext>(PaymentsNames.Module);
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IPaymentReadStore, PaymentReadStore>();
        return services;
    }
}
