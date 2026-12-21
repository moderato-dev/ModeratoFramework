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

/// <summary>Registers the module's database: explicit, no scanning.</summary>
public static class PaymentsDatabaseServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="PaymentsDbContext"/> on connection string <see cref="PaymentsNames.ConnectionStringName"/>
    /// (else <c>Default</c>) with tenant isolation and the module's idempotency store (committed with the use case),
    /// the repository and the read store. The outbox and auditing are added through the module's messaging builder.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configuration">The configuration with the connection string.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddPaymentsDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Read when the first DbContext is built, not now: build-time OpenAPI generation runs Program without
        // connection strings.
        services.AddDbContext<PaymentsDbContext>(options => options
            .UseSqlServer(configuration.GetConnectionString(PaymentsNames.ConnectionStringName)
                ?? configuration.GetConnectionString("Default")
                ?? throw new InvalidOperationException(
                    $"Connection string '{PaymentsNames.ConnectionStringName}' (or 'Default') is missing."))
            .UseTenantIsolation());
        services.AddEntityFrameworkIdempotency<PaymentsDbContext>(PaymentsNames.Module);
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IPaymentReadStore, PaymentReadStore>();
        return services;
    }
}
