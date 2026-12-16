using Banking.Application.Accounts.CustomerAccounts;
using Banking.Application.Customers.EligibleCustomers;
using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.Shared;
using Banking.Infrastructure.Database.Accounts;
using Banking.Infrastructure.Database.Customers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.MultiTenancy;

namespace Banking.Infrastructure.Database;

/// <summary>Registers the module's database: explicit, no scanning.</summary>
public static class BankingDatabaseServiceCollectionExtensions
{
    // <snippet:add-banking-database>
    /// <summary>
    /// Adds <see cref="BankingDbContext"/> on connection string <see cref="BankingNames.ConnectionStringName"/> with tenant
    /// isolation, the repositories, the read stores and the module's idempotency store (committed with the use case).
    /// The outbox and auditing are added through the module's messaging builder.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configuration">The configuration with the connection string.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddBankingDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Read when the first DbContext is built, not now: build-time OpenAPI generation runs Program without connection strings.
        services.AddDbContext<BankingDbContext>(options => options
            .UseSqlServer(configuration.GetConnectionString(BankingNames.ConnectionStringName)
                ?? throw new InvalidOperationException($"Connection string '{BankingNames.ConnectionStringName}' is missing."))
            .UseTenantIsolation());
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<IEligibleCustomersReadStore, EligibleCustomersReadStore>();
        services.AddScoped<ICustomerAccountsReadStore, CustomerAccountsReadStore>();
        services.AddEntityFrameworkIdempotency<BankingDbContext>(BankingNames.Module);
        return services;
    }
    // </snippet:add-banking-database>
}
