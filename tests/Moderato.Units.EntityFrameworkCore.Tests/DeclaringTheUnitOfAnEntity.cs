using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.Units.EntityFrameworkCore.Tests.Fixtures;
using Moderato.Units.Primitives;

namespace Moderato.Units.EntityFrameworkCore.Tests;

public sealed class DeclaringTheUnitOfAnEntity
{
    private static IEntityType TypeOf<TEntity>(DbContext db) => db.Model.FindEntityType(typeof(TEntity))!;

    private static string[] Indexes<TEntity>(DbContext db) =>
        [.. TypeOf<TEntity>(db).GetIndexes().Select(index => string.Join(",", index.Properties.Select(p => p.Name)))];

    [Fact]
    public void Adds_a_required_key_column_named_after_the_unit_type()
    {
        using var db = BoardDbContext.Create(TestUnits.InStudio);

        var key = TypeOf<Item>(db).FindProperty("ProjectId")!;

        Assert.Equal("ProjectId", UnitOwnership.KeyOf<Project>());
        Assert.Equal(typeof(UnitId), key.ClrType);
        Assert.False(key.IsNullable);
        Assert.Equal("uniqueidentifier", key.GetColumnType());
        Assert.Null(TypeOf<Item>(db).FindProperty("WorkspaceId"));
    }

    [Fact]
    public void Indexes_every_stored_unit_after_the_tenant()
    {
        using var alone = BoardDbContext.Create(TestUnits.InStudio);
        using var tenants = TenantBoardDbContext.Create(TestUnits.Acme, TestUnits.InStudio);

        Assert.Contains("ProjectId", Indexes<Item>(alone));
        Assert.Contains("TenantId,ProjectId", Indexes<Item>(tenants));
        Assert.Contains("TenantId,WorkspaceId", Indexes<Report>(tenants));
    }

    [Fact]
    public void Refers_to_the_own_and_the_higher_unit_together_when_it_stores_both()
    {
        using var db = BoardDbContext.Create(TestUnits.InStudio);

        var reference = Assert.Single(TypeOf<Report>(db).GetForeignKeys());

        Assert.Equal(typeof(Project), reference.PrincipalEntityType.ClrType);
        Assert.Equal(["ProjectId", "WorkspaceId"], reference.Properties.Select(p => p.Name));
        Assert.Equal(["Id", "ParentId"], reference.PrincipalKey.Properties.Select(p => p.Name));
        Assert.DoesNotContain(
            TypeOf<Item>(db).GetForeignKeys(),
            key => key.PrincipalEntityType.ClrType == typeof(Project));
    }

    [Fact]
    public void Shows_which_entities_say_where_they_belong()
    {
        using var db = new UndeclaredDbContext();

        Assert.False(TypeOf<Holiday>(db).DeclaresUnit());
        Assert.True(TypeOf<Item>(db).DeclaresUnit());
        Assert.True(TypeOf<RoutingRule>(db).DeclaresUnit());
        Assert.True(TypeOf<Workspace>(db).DeclaresUnit());
    }

    [Fact]
    public void Refuses_a_second_level() =>
        Fails("one level", model =>
        {
            model.Entity<Item>().IsOwnedBy<Workspace>();
            model.Entity<Item>().IsOwnedBy<Project>();
        });

    [Fact]
    public void Refuses_to_store_a_unit_type_that_is_not_higher() =>
        Fails("not above", model => model.Entity<Item>().IsOwnedBy<Workspace>().WithHigherUnitsUpTo<Project>());

    [Fact]
    public void Refuses_higher_units_whose_unit_type_is_not_mapped() =>
        Fails("IsUnit()", model => model.Entity<Item>().IsOwnedBy<Project>().WithHigherUnitsUpTo<Workspace>());

    [Fact]
    public void Refuses_a_unit_owned_row_without_a_tenant_in_an_app_with_tenants() =>
        Fails("IsTenantOwned()", model => model.Entity<Item>().IsOwnedBy<Project>());

    [Fact]
    public void Refuses_queries_when_UseUnitIsolation_is_missing()
    {
        using var db = new NotConfiguredDbContext();

        var error = Assert.Throws<InvalidOperationException>(() => db.Set<Item>().ToQueryString());

        Assert.Contains("UseUnitIsolation", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_a_DbContext_that_does_not_expose_its_unit_isolation()
    {
        using var db = new NotIsolatedDbContext();

        var error = Assert.Throws<InvalidOperationException>(() => db.Model);

        Assert.Contains(nameof(IUnitIsolatedDbContext), error.Message, StringComparison.Ordinal);
    }

    private static void Fails(string expected, Action<ModelBuilder> configure)
    {
        using var db = new FailingDbContext(configure);

        var error = Assert.Throws<InvalidOperationException>(() => db.Model);

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    private static DbContextOptions Isolated =>
        new DbContextOptionsBuilder()
            .UseSqlServer("Server=unused")
            .UseTenantIsolation()
            .UseUnitIsolation()
            .EnableServiceProviderCaching(false)
            .Options;

    // Without service provider caching every test builds its own model.
    private sealed class FailingDbContext(
        Action<ModelBuilder> configure
    ) : DbContext(Isolated),
        IUnitIsolatedDbContext,
        ITenantIsolatedDbContext
    {
        public UnitIsolation UnitIsolation { get; } = new(new FixedUnitContext(TestUnits.InStudio));

        public TenantIsolation TenantIsolation { get; } = new(new FixedTenantContext(TestUnits.Acme));

        protected override void OnModelCreating(ModelBuilder modelBuilder) => configure(modelBuilder);
    }

    private sealed class UndeclaredDbContext() : DbContext(
        new DbContextOptionsBuilder().UseSqlServer("Server=unused").UseUnitIsolation().Options), IUnitIsolatedDbContext
    {
        public UnitIsolation UnitIsolation { get; } = new(new FixedUnitContext(TestUnits.InStudio));

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Workspace>().IsUnit();
            modelBuilder.Entity<Holiday>();
            modelBuilder.Entity<RoutingRule>().Ignore(rule => rule.Items).IsSharedAcrossUnits();
            modelBuilder.Entity<Item>().IsOwnedBy<Project>();
        }
    }

    private sealed class NotIsolatedDbContext()
        : DbContext(new DbContextOptionsBuilder().UseSqlServer("Server=unused").UseUnitIsolation().Options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<Item>().IsOwnedBy<Project>();
    }

    private sealed class NotConfiguredDbContext()
        : DbContext(new DbContextOptionsBuilder().UseSqlServer("Server=unused").Options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<Item>().IsOwnedBy<Project>();
    }
}
