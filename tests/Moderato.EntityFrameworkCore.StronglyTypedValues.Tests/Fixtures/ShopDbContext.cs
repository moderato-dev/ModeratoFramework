using Microsoft.EntityFrameworkCore;
using Moderato.StronglyTypedValues;

namespace Moderato.EntityFrameworkCore.StronglyTypedValues.Tests.Fixtures;

/// <summary>A module's DbContext: the registered catalogs come from DI; no code per ID.</summary>
public sealed class ShopDbContext(
    DbContextOptions<ShopDbContext> options,
    IEnumerable<IStronglyTypedValueCatalog> idCatalogs
) : DbContext(options)
{
    public DbSet<CustomerRow> Customers => Set<CustomerRow>();

    public DbSet<BranchRow> Branches => Set<BranchRow>();

    public DbSet<OrderRow> Orders => Set<OrderRow>();

    public DbSet<CurrencyRow> Currencies => Set<CurrencyRow>();

    public DbSet<InvoiceRow> Invoices => Set<InvoiceRow>();

    /// <summary>Options for SQL Server; model building and <c>ToQueryString</c> do not connect.</summary>
    public static ShopDbContext Create(string connectionString = "Server=unused;Database=unused") =>
        new(
            new DbContextOptionsBuilder<ShopDbContext>().UseSqlServer(connectionString).Options,
            [TestsStronglyTypedValues.Catalog]);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(idCatalogs);
        configurationBuilder.Properties<InvoiceAmount>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("shop");
        modelBuilder.Entity<CustomerRow>().ToTable("Customers");
        modelBuilder.Entity<BranchRow>().ToTable("Branches");
        modelBuilder.Entity<OrderRow>(order =>
        {
            order.ToTable("Orders");
            // no element conversion here: UseStronglyTypedValues sets it
            order.PrimitiveCollection(o => o.ReplacedOrders);
            order.Ignore(o => o.MergedOrders);
            order.PrimitiveCollection<List<OrderId>>("_mergedOrders").HasColumnName("MergedOrders");
        });
        modelBuilder.Entity<InvoiceRow>().ToTable("Invoices");
        modelBuilder.Entity<CurrencyRow>(currency =>
        {
            currency.ToTable("Currencies");
            currency.HasKey(c => c.Code);
            currency.Property(c => c.Code).HasMaxLength(3);
        });
    }
}

public sealed class CustomerRow
{
    public CustomerId Id { get; set; }

    public required string Name { get; set; }

    public BranchId? HomeBranch { get; set; }

    public CustomerEmail? Email { get; set; }
}

public sealed class BranchRow
{
    public BranchId Id { get; set; }

    public required string Name { get; set; }
}

public sealed class OrderRow
{
    private readonly List<OrderId> _mergedOrders = [];

    public OrderId Id { get; set; }

    public CustomerId CustomerId { get; set; }

    public CurrencyCode Currency { get; set; }

    public ICollection<OrderId> ReplacedOrders { get; } = [];

    public IReadOnlyCollection<OrderId> MergedOrders => _mergedOrders;

    public void Merge(OrderId orderId) => _mergedOrders.Add(orderId);
}

public sealed class CurrencyRow
{
    public CurrencyCode Code { get; set; }

    public required string Name { get; set; }
}

public sealed class InvoiceRow
{
    public InvoiceNumber Id { get; set; }

    public InvoiceAmount Amount { get; set; }
}
