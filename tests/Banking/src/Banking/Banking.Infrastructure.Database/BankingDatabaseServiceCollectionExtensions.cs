using Banking.Application.Accounts;
using Banking.Application.Customers;
using Banking.Application.SafeDepositBoxes;
using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.Shared;
using Banking.Domain.Transfers;
using Banking.Infrastructure.Database.Accounts;
using Banking.Infrastructure.Database.Customers;
using Banking.Infrastructure.Database.SafeDepositBoxes;
using Banking.Infrastructure.Database.Transfers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Units;

namespace Banking.Infrastructure.Database;

public static class BankingDatabaseServiceCollectionExtensions
{
    // <snippet:add-banking-database>
    public static IServiceCollection AddBankingDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Read at the first DbContext, not now: build-time OpenAPI generation runs Program without connection strings.
        services.AddDbContext<BankingDbContext>(options => options
            .UseSqlServer(configuration.GetConnectionString(BankingNames.ConnectionStringName)
                ?? configuration.GetConnectionString(BankingNames.DefaultConnectionStringName)
                ?? throw new InvalidOperationException($"No connection string {BankingNames.ConnectionStringName} "
                    + $"or {BankingNames.DefaultConnectionStringName}."))
            .UseTenantIsolation().UseUnitIsolation());   // units: only in an app that has them
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IAccountRepository, AccountRepository>();
        // <snippet-hide> the transfer repository and the read stores: the same shape
        services.AddScoped<ITransferRepository, TransferRepository>();
        services.AddScoped<IEligibleCustomersReadStore, EligibleCustomersReadStore>();
        services.AddScoped<ICustomerAccountsReadStore, CustomerAccountsReadStore>();
        services.AddScoped<IBoxesInRegionReadStore, BoxesInRegionReadStore>();
        services.AddUnitTree<BankingDbContext>(units => units.ReserveOldSlugs());   // an old slug keeps redirecting
        // </snippet-hide>
        services.AddEntityFrameworkIdempotency<BankingDbContext>(BankingNames.Module);
        return services;
    }
    // </snippet:add-banking-database>
}
