using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.Shared;
using Banking.Domain.Transfers;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Idempotency.EntityFrameworkCore;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.StronglyTypedValues;
using Moderato.StronglyTypedValues.EntityFrameworkCore;
using Moderato.Units;
using Banking.Infrastructure.Database.Configurations;

namespace Banking.Infrastructure.Database;

// <snippet:banking-db-context>
public sealed partial class BankingDbContext(
    DbContextOptions<BankingDbContext> options,
    ITenantContext tenantContext,
    IUnitContext unitContext,                   // only in an app with units (units.md)
    IEnumerable<IStronglyTypedValueCatalog> idCatalogs
) : DbContext(options),
    ITenantIsolatedDbContext
{
    // <snippet-hide> DbSets
    internal DbSet<Customer> Customers => Set<Customer>();
    internal DbSet<Account> Accounts => Set<Account>();
    internal DbSet<Transfer> Transfers => Set<Transfer>();
    // </snippet-hide>

    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(idCatalogs);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(BankingNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        // <snippet-hide> units (units.md); Customer (PrimaryAccount as a complex property), Transfer: the same shape
        MapUnits(modelBuilder);
        modelBuilder.ApplyConfiguration(new CustomerEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new TransferEntityTypeConfiguration());
        // </snippet-hide>
        modelBuilder.ApplyConfiguration(new AccountEntityTypeConfiguration());
    }
}
// </snippet:banking-db-context>
