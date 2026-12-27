using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore;
using Moderato.Idempotency.EntityFrameworkCore;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Payments.Application.Payments;
using Payments.Domain.Payments;
using Payments.Domain.Shared;
using Payments.Infrastructure.Database.Payments;

namespace Payments.Infrastructure.Database;

public static class PaymentsDatabaseServiceCollectionExtensions
{
    public static IServiceCollection AddPaymentsDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<PaymentsDbContext>(
            configuration,
            PaymentsNames.Module,
            options => options.UseTenantIsolation());
        services.AddEntityFrameworkIdempotency<PaymentsDbContext>(PaymentsNames.Module);
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IPaymentReadStore, PaymentReadStore>();
        return services;
    }
}
