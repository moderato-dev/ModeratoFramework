using Microsoft.EntityFrameworkCore;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests.Fixtures;

/// <summary>The storage model: rows, separate from the aggregate; the version lives on the root row only.</summary>
public sealed class CrmDbContext(
    DbContextOptions<CrmDbContext> options
) : DbContext(options)
{
    public DbSet<CustomerRow> Customers => Set<CustomerRow>();

    public static CrmDbContext Create(string connectionString = "Server=unused;Database=unused") =>
        new(new DbContextOptionsBuilder<CrmDbContext>().UseSqlServer(connectionString).Options);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("crm");
        modelBuilder.Entity<CustomerRow>(customer =>
        {
            customer.ToTable("Customers");
            customer.HasVersion(c => c.Version);
            customer.HasMany(c => c.Addresses).WithOne().HasForeignKey(a => a.CustomerId);
        });
        modelBuilder.Entity<AddressRow>().ToTable("Addresses");
    }
}

public sealed class CustomerRow
{
    public long Id { get; set; }

    public required string Name { get; set; }

    public long Version { get; set; }

    public ICollection<AddressRow> Addresses { get; } = [];

    public static CustomerRow From(Customer customer)
    {
        var row = new CustomerRow { Name = customer.Name };
        row.ApplyFrom(customer);
        return row;
    }

    public Customer ToDomain() => new(Id, Name, Addresses.OrderBy(a => a.Id).Select(a => a.Line), Version);

    public void ApplyFrom(Customer customer)
    {
        Name = customer.Name;
        foreach (var line in customer.Addresses.Skip(Addresses.Count))
        {
            Addresses.Add(new AddressRow { Line = line });
        }
    }
}

public sealed class AddressRow
{
    public long Id { get; set; }

    public long CustomerId { get; set; }

    public required string Line { get; set; }
}
