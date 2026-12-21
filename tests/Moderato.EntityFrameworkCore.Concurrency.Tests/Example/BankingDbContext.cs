using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.StronglyTypedValues;
using Moderato.MultiTenancy.Abstractions;
using Moderato.StronglyTypedValues;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests.Example;

/// <summary>
/// A module's DbContext: typed IDs from the registered catalogs, tenant-owned rows, a version on the root row.
/// </summary>
public sealed class BankingDbContext(
    DbContextOptions<BankingDbContext> options,
    IEnumerable<IStronglyTypedValueCatalog> idCatalogs,
    ITenantContext tenantContext
) : DbContext(options),
    ITenantIsolatedDbContext
{
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    public DbSet<CustomerRow> Customers => Set<CustomerRow>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.UseStronglyTypedValues(idCatalogs);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("banking");
        modelBuilder.Entity<CustomerRow>(customer =>
        {
            customer.ToTable("Customers");
            customer.IsTenantOwned();
            customer.HasVersion(c => c.Version);
            customer.HasMany(c => c.Accounts).WithOne().HasForeignKey(a => a.CustomerId);
        });
        modelBuilder.Entity<AccountRow>(account =>
        {
            account.ToTable("Accounts");
            account.IsTenantOwned();
            account.Property(a => a.Name).HasMaxLength(100);
        });
    }
}

/// <summary>Storage model: separate from the aggregate.</summary>
public sealed class CustomerRow
{
    public CustomerId Id { get; set; }

    public long Version { get; set; }

    public ICollection<AccountRow> Accounts { get; } = [];

    public CustomerAccounts ToDomain() => new(Id, Accounts.ToDictionary(a => a.Id, a => a.Name), Version);

    public void ApplyFrom(CustomerAccounts customer)
    {
        foreach (var (accountId, name) in customer.Accounts.Where(a => Accounts.All(row => row.Id != a.Key)))
        {
            Accounts.Add(new AccountRow { Id = accountId, Name = name });
        }
    }
}

public sealed class AccountRow
{
    public AccountId Id { get; set; }

    public CustomerId CustomerId { get; set; }

    public required string Name { get; set; }
}
