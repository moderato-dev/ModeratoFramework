using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Moderato.EntityFrameworkCore.Combined.Tests.Fixtures;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.Combined.Tests;

/// <summary>
/// One model built from every package's configuration: each keeps its own part, none undoes another's.
/// </summary>
public sealed class TheCombinedModel
{
    private static readonly IModel Model = BuildModel();

    private static readonly string[] ShadowColumns = ["TenantId", "CreatedAt", "CreatedBy", "ChangedAt", "ChangedBy"];

    [Theory]
    [InlineData(OutboxTables.OutboxTableName)]
    [InlineData(OutboxTables.InboxTableName)]
    public void Outbox_and_inbox_rows_are_not_tenant_owned(string table)
    {
        var entityType = Assert.Single(Model.GetEntityTypes(), e => e.GetTableName() == table);

        Assert.Null(entityType.FindProperty(TenantOwnership.TenantIdProperty));
        Assert.Empty(entityType.GetDeclaredQueryFilters());
    }

    [Theory]
    [InlineData(typeof(OrderRow))]
    [InlineData(typeof(OrderLineRow))]
    public void Tenant_owned_rows_have_the_tenant_filter_and_the_audit_columns(Type row)
    {
        var entityType = Model.FindEntityType(row)!;

        Assert.Equal([TenantOwnership.QueryFilterName], entityType.GetDeclaredQueryFilters().Select(f => f.Key));
        Assert.All(ShadowColumns, name => Assert.True(entityType.FindProperty(name)!.IsShadowProperty()));
    }

    [Theory]
    [InlineData(typeof(OrderRow))]
    [InlineData(typeof(OrderLineRow))]
    public void Typed_IDs_are_identity_keys(Type row)
    {
        var key = Assert.Single(Model.FindEntityType(row)!.FindPrimaryKey()!.Properties);

        Assert.Equal(ValueGenerated.OnAdd, key.ValueGenerated);
        Assert.NotNull(key.GetTypeMapping().Converter);
    }

    [Fact]
    public void The_version_is_a_concurrency_token_the_database_never_generates()
    {
        var version = Model.FindEntityType(typeof(OrderRow))!.FindProperty(nameof(OrderRow.Version))!;

        Assert.Equal((true, ValueGenerated.Never), (version.IsConcurrencyToken, version.ValueGenerated));
    }

    [Fact]
    public void A_directly_mapped_aggregate_has_its_version_as_concurrency_token_and_no_events()
    {
        var basket = Model.FindEntityType(typeof(Basket))!;
        var version = basket.FindProperty(nameof(Basket.Version))!;

        Assert.Equal((true, ValueGenerated.Never), (version.IsConcurrencyToken, version.ValueGenerated));
        Assert.Null(basket.FindNavigation(nameof(Basket.Events)));
    }

    [Fact]
    public void An_owned_child_table_has_the_tenant_and_audit_columns_and_is_filtered_through_its_owner()
    {
        var line = Model.FindEntityType(typeof(BasketLine))!;

        Assert.True(line.IsOwned());
        Assert.Equal("BasketLines", line.GetTableName());
        Assert.All(ShadowColumns, name => Assert.True(line.FindProperty(name)!.IsShadowProperty()));
        Assert.Empty(line.GetDeclaredQueryFilters());
        Assert.Equal(
            [TenantOwnership.QueryFilterName],
            Model.FindEntityType(typeof(Basket))!.GetDeclaredQueryFilters().Select(f => f.Key));
    }

    // Model building does not connect.
    private static IModel BuildModel()
    {
        using var db = new OrdersDbContext(
            new DbContextOptionsBuilder<OrdersDbContext>().UseSqlServer(
                "Server=unused;Database=unused").UseTenantIsolation().Options,
            new HostScope(),
            [TestsStronglyTypedValues.Catalog]);
        return db.Model;
    }

    private sealed class HostScope : ITenantContext
    {
        public TenantId? TenantId => null;
    }
}
