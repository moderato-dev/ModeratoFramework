using Microsoft.EntityFrameworkCore;

namespace Moderato.EntityFrameworkCore.Querying.Tests.Fixtures;

public sealed class ShopDbContext(
    DbContextOptions<ShopDbContext> options
) : DbContext(options)
{
    public DbSet<ProductRow> Products => Set<ProductRow>();

    public static ShopDbContext Create(string connectionString = "Server=unused;Database=unused") =>
        new(new DbContextOptionsBuilder<ShopDbContext>().UseSqlServer(connectionString).Options);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("shop");
        modelBuilder.Entity<ProductRow>().ToTable("Products");
    }
}

public sealed class ProductRow
{
    public long Id { get; set; }

    public required string Name { get; set; }

    public int PriceInCents { get; set; }
}

public sealed record ProductListItem(long ProductId, string Name);
