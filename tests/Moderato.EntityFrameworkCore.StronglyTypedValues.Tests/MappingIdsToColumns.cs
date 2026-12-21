using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Moderato.EntityFrameworkCore.StronglyTypedValues.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.StronglyTypedValues.Tests;

/// <summary>
/// <c>configurationBuilder.UseStronglyTypedValues(catalogs)</c> in <c>ConfigureConventions</c> maps every ID of the
/// registered catalogs to the column of its underlying value. The model is built without a database.
/// </summary>
public sealed class MappingIdsToColumns : IDisposable
{
    private readonly ShopDbContext _db = ShopDbContext.Create();

    public void Dispose() => _db.Dispose();

    private IProperty Property<TRow>(string name) => _db.Model.FindEntityType(typeof(TRow))!.FindProperty(name)!;

    [Theory]
    [InlineData(typeof(CustomerRow), nameof(CustomerRow.Id), "bigint")]
    [InlineData(typeof(BranchRow), nameof(BranchRow.Id), "int")]
    [InlineData(typeof(OrderRow), nameof(OrderRow.Id), "uniqueidentifier")]
    [InlineData(typeof(OrderRow), nameof(OrderRow.CustomerId), "bigint")]
    [InlineData(typeof(CurrencyRow), nameof(CurrencyRow.Code), "nvarchar(3)")]
    public void Stores_an_id_as_its_underlying_value(Type row, string property, string columnType) =>
        Assert.Equal(columnType, _db.Model.FindEntityType(row)!.FindProperty(property)!.GetColumnType());

    [Fact]
    public void Stores_a_nullable_id_in_a_nullable_column()
    {
        var homeBranch = Property<CustomerRow>(nameof(CustomerRow.HomeBranch));

        Assert.True(homeBranch.IsNullable);
        Assert.Equal("int", homeBranch.GetColumnType());
    }

    [Fact]
    public void Makes_long_and_int_id_keys_identity_columns()
    {
        foreach (var key in new[] {
            Property<CustomerRow>(nameof(CustomerRow.Id)),
            Property<BranchRow>(nameof(BranchRow.Id))
        })
        {
            Assert.Equal(ValueGenerated.OnAdd, key.ValueGenerated);
            Assert.Equal(SqlServerValueGenerationStrategy.IdentityColumn, key.GetValueGenerationStrategy());
        }
    }

    [Fact]
    public void Stores_a_value_object_as_its_underlying_value()
    {
        var email = Property<CustomerRow>(nameof(CustomerRow.Email));

        Assert.Equal("nvarchar(max)", email.GetColumnType());
        Assert.Equal("a@b", email.GetTypeMapping().Converter!.ConvertToProvider(CustomerEmail.From("a@b")));
        Assert.Equal(
            CustomerEmail.From("not validated"),
            email.GetTypeMapping().Converter!.ConvertFromProvider("not validated"));
    }

    [Fact]
    public void Stores_a_primitive_collection_of_ids_as_a_json_array_of_underlying_values()
    {
        var replacedOrders = Property<OrderRow>(nameof(OrderRow.ReplacedOrders));
        var orderId = new OrderId(Guid.CreateVersion7());

        var element = replacedOrders.GetElementType()!.GetTypeMapping();

        Assert.Equal("nvarchar(max)", replacedOrders.GetColumnType());
        Assert.Equal(orderId.Value, element.Converter!.ConvertToProvider(orderId));
        Assert.Equal(orderId, element.Converter.ConvertFromProvider(orderId.Value));
    }

    [Fact]
    public void A_decimal_value_object_takes_the_precision_set_in_ConfigureConventions() =>
        Assert.Equal("decimal(18,2)", Property<InvoiceRow>(nameof(InvoiceRow.Amount)).GetColumnType());

    [Fact]
    public void Never_generates_a_key_of_an_id_owned_elsewhere()
    {
        var key = Property<InvoiceRow>(nameof(InvoiceRow.Id));

        Assert.Equal(ValueGenerated.Never, key.ValueGenerated);
        Assert.Equal("bigint", key.GetColumnType());
    }

    [Fact]
    public void Leaves_guid_and_string_id_keys_to_the_domain()
    {
        Assert.Equal(ValueGenerated.Never, Property<OrderRow>(nameof(OrderRow.Id)).ValueGenerated);
        Assert.Equal(ValueGenerated.Never, Property<CurrencyRow>(nameof(CurrencyRow.Code)).ValueGenerated);
    }

    [Fact]
    public void Translates_an_id_comparison_to_a_parameter_of_the_underlying_type()
    {
        var customerId = new CustomerId(42);

        var sql = _db.Customers.Where(c => c.Id == customerId).ToQueryString();

        Assert.Contains("DECLARE @customerId bigint = CAST(42 AS bigint);", sql, StringComparison.Ordinal);
        Assert.Contains("WHERE [c].[Id] = @customerId", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Translates_contains_over_a_list_of_ids_to_sql()
    {
        List<OrderId> orderIds = [new(Guid.CreateVersion7()), new(Guid.CreateVersion7())];

        var sql = _db.Orders.Where(o => orderIds.Contains(o.Id)).ToQueryString();

        Assert.Contains("[o].[Id] IN (", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_missing_catalogs()
    {
        using var db = new WithoutCatalogsDbContext();

        Assert.Throws<ArgumentNullException>(() => db.Model);
    }

    [Fact]
    public void Cannot_map_an_id_whose_catalog_is_not_registered()
    {
        using var db = new WithoutRegisteredCatalogDbContext();

        Assert.Throws<InvalidOperationException>(() => db.Model);
    }

    private sealed class WithoutRegisteredCatalogDbContext() : DbContext(
        new DbContextOptionsBuilder().UseSqlServer("Server=unused").Options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
            configurationBuilder.UseStronglyTypedValues([]);

        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<BranchRow>();
    }

    /// <summary>
    /// Its own type: EF Core caches the model per DbContext type, so a misconfigured model must not be shared.
    /// </summary>
    private sealed class WithoutCatalogsDbContext() : DbContext(
        new DbContextOptionsBuilder().UseSqlServer("Server=unused").Options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
            configurationBuilder.UseStronglyTypedValues(null!);
    }
}
