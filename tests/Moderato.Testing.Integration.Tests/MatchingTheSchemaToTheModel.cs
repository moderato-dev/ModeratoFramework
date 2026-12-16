using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Testing.Integration.Tests.Fixtures;
using Xunit.Sdk;

namespace Moderato.Testing.Integration.Tests;

/// <summary>
/// The migrations own the schema and the DbContext only maps it (ADR-0005), so a test compares the two: every mapped table,
/// column (store type, nullability) and sequence must exist as mapped, and a NOT NULL column the model does not know needs a
/// default. Every difference is listed at once.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MatchingTheSchemaToTheModel(ShopDatabase database) : IClassFixture<ShopDatabase>
{
    [Fact]
    public async Task A_model_that_maps_the_schema_passes_with_unmapped_nullable_defaulted_and_identity_columns()
    {
        await using var context = database.Context(ShopModel.Matching);

        await SchemaAssert.MatchesModelAsync(context);
    }

    [Fact]
    public async Task The_DbContext_is_resolved_from_the_hosts_services()
    {
        await using var services = new ServiceCollection()
            .AddDbContext<ShopContext>(options => options.UseSqlServer(database.Database.ConnectionString))
            .BuildServiceProvider();

        await SchemaAssert.MatchesModelAsync<ShopContext>(services);
    }

    [Fact]
    public async Task A_missing_table_fails() =>
        await AssertFailsWith(ShopModel.MissingTable, "table shop.Invoices is missing");

    [Fact]
    public async Task A_missing_column_fails() =>
        await AssertFailsWith(ShopModel.MissingColumn, "column shop.Products.Color is missing");

    [Fact]
    public async Task Another_store_type_fails() =>
        await AssertFailsWith(ShopModel.OtherLength, "column shop.Products.Name: model nvarchar(200), database nvarchar(100)");

    [Fact]
    public async Task Another_nullability_fails() =>
        await AssertFailsWith(ShopModel.OtherNullability, "column shop.Products.Note: model NOT NULL, database NULL");

    [Fact]
    public async Task A_missing_sequence_fails() =>
        await AssertFailsWith(ShopModel.MissingSequence, "sequence shop.InvoiceNumbers is missing");

    [Fact]
    public async Task A_required_column_without_a_default_that_the_model_does_not_map_fails() =>
        await AssertFailsWith(ShopModel.OrdersWithoutMandatory, "column shop.Orders.Mandatory is NOT NULL without a default and not in the model");

    [Fact]
    public async Task Every_difference_is_listed_in_one_failure()
    {
        await using var context = database.Context(ShopModel.EverythingWrong);

        var failure = await Assert.ThrowsAnyAsync<XunitException>(() => SchemaAssert.MatchesModelAsync(context));

        Assert.Contains("ShopContext", failure.Message, StringComparison.Ordinal);
        Assert.Contains("table shop.Invoices is missing", failure.Message, StringComparison.Ordinal);
        Assert.Contains("column shop.Products.Color is missing", failure.Message, StringComparison.Ordinal);
    }

    private async Task AssertFailsWith(ShopModel model, string difference)
    {
        await using var context = database.Context(model);

        var failure = await Assert.ThrowsAnyAsync<XunitException>(() => SchemaAssert.MatchesModelAsync(context));

        Assert.Contains(difference, failure.Message, StringComparison.Ordinal);
    }
}

/// <summary>A schema made by a migration: products, orders with an identity and a required column, a sequence.</summary>
public sealed class ShopDatabase(TestSqlServer sqlServer) : DatabaseFixture(sqlServer)
{
    public ShopContext Context(ShopModel model) =>
        new(new DbContextOptionsBuilder<ShopContext>().UseSqlServer(Database.ConnectionString).Options) { Scenario = model };

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await Sql.ExecuteAsync(connectionString, "EXEC('CREATE SCHEMA shop')");
        await Sql.ExecuteAsync(connectionString, """
            CREATE TABLE shop.Products (
                Id bigint NOT NULL CONSTRAINT PK_Products PRIMARY KEY,
                Name nvarchar(100) NOT NULL,
                Price decimal(19, 2) NOT NULL,
                Code varchar(20) NOT NULL,
                Note nvarchar(max) NULL,
                AddedAt datetimeoffset NOT NULL,
                Version rowversion NOT NULL,
                Unmapped int NULL,
                Defaulted int NOT NULL CONSTRAINT DF_Products_Defaulted DEFAULT 0);
            CREATE TABLE shop.Orders (Id bigint IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Orders PRIMARY KEY, Mandatory int NOT NULL);
            CREATE SEQUENCE shop.OrderNumbers AS bigint START WITH 1;
            """);
    }
}

public enum ShopModel
{
    Matching,
    MissingTable,
    MissingColumn,
    OtherLength,
    OtherNullability,
    MissingSequence,
    OrdersWithoutMandatory,
    EverythingWrong,
}

public sealed class Product
{
    public long Id { get; set; }

    public required string Name { get; set; }

    public decimal Price { get; set; }

    public required string Code { get; set; }

    public string? Note { get; set; }

    public DateTimeOffset AddedAt { get; set; }
}

public sealed class Order
{
    public long Id { get; set; }

    public int Mandatory { get; set; }
}

public sealed class Invoice
{
    public long Id { get; set; }
}

/// <summary>One DbContext type, one model per <see cref="ShopModel"/> (its own model cache key).</summary>
public sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
{
    public ShopModel Scenario { get; init; } = ShopModel.Matching;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.ReplaceService<IModelCacheKeyFactory, PerShopModel>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var model = Scenario;
        var isWrong = model == ShopModel.EverythingWrong;
        modelBuilder.HasDefaultSchema("shop");
        modelBuilder.HasSequence<long>(model == ShopModel.MissingSequence ? "InvoiceNumbers" : "OrderNumbers");
        modelBuilder.Entity<Product>(product =>
        {
            product.ToTable("Products");
            product.Property(p => p.Id).ValueGeneratedNever();
            product.Property(p => p.Name).HasMaxLength(model == ShopModel.OtherLength ? 200 : 100);
            product.Property(p => p.Price).HasPrecision(19, 2);
            product.Property(p => p.Code).HasMaxLength(20).IsUnicode(false);
            product.Property(p => p.Note).IsRequired(model == ShopModel.OtherNullability);
            product.Property<byte[]>("Version").IsRowVersion().IsRequired();
            if (model == ShopModel.MissingColumn || isWrong) product.Property<string>("Color").HasMaxLength(20);
        });
        modelBuilder.Entity<Order>(order =>
        {
            order.ToTable("Orders");
            if (model == ShopModel.OrdersWithoutMandatory) order.Ignore(o => o.Mandatory);
        });
        if (model == ShopModel.MissingTable || isWrong) modelBuilder.Entity<Invoice>().ToTable("Invoices");
    }
}

/// <summary>The model cache key of <see cref="ShopContext"/>: its type and its scenario.</summary>
public sealed class PerShopModel : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime) => (context.GetType(), ((ShopContext)context).Scenario, designTime);
}
