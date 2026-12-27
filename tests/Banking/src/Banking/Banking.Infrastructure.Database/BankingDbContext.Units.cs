using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.Transfers;
using Microsoft.EntityFrameworkCore;
using Moderato.Units.EntityFrameworkCore;
using Banking.Infrastructure.Database.Configurations;

namespace Banking.Infrastructure.Database;

// <snippet:unit-mapping>
public sealed partial class BankingDbContext : IUnitIsolatedDbContext
{
    public UnitIsolation UnitIsolation { get; } = new(unitContext);

    private static void MapUnits(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new RegionEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new BranchEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new SafeDepositBoxEntityTypeConfiguration());
        modelBuilder.Entity<Customer>().IsSharedAcrossUnits();   // the same in every branch
        // <snippet-hide> Account, Transfer: the same
        modelBuilder.Entity<Account>().IsSharedAcrossUnits();
        modelBuilder.Entity<Transfer>().IsSharedAcrossUnits();
        // </snippet-hide>
    }
}
// </snippet:unit-mapping>
