using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Moderato.EntityFrameworkCore.MultiTenancy.Tests.Fixtures;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.MultiTenancy.Tests;

/// <summary><c>builder.IsTenantOwned()</c> per row type, explicit; the model is built without a database.</summary>
public sealed class MarkingRowsAsTenantOwned
{
    private static IEntityType NoteType(DbContext db) => db.Model.FindEntityType(typeof(NoteRow))!;

    [Fact]
    public void Adds_a_required_TenantId_column_the_row_type_does_not_need_to_declare()
    {
        using var db = NotesDbContext.Create(Tenants.Acme);

        var tenant = NoteType(db).FindProperty(TenantOwnership.TenantIdProperty)!;

        Assert.True(tenant.IsShadowProperty());
        Assert.Equal(typeof(TenantId), tenant.ClrType);
        Assert.False(tenant.IsNullable);
        Assert.Equal("uniqueidentifier", tenant.GetColumnType());
    }

    [Fact]
    public void Indexes_the_TenantId_column()
    {
        using var db = NotesDbContext.Create(Tenants.Acme);

        Assert.Contains(
            NoteType(db).GetIndexes(),
            index => index.Properties is [{ Name: TenantOwnership.TenantIdProperty }]);
    }

    [Fact]
    public void Leaves_rows_that_are_not_marked_global()
    {
        using var db = NotesDbContext.Create(Tenants.Acme);

        Assert.Null(db.Model.FindEntityType(typeof(FolderRow))!.FindProperty(TenantOwnership.TenantIdProperty));
    }

    [Fact]
    public void Builds_one_model_for_all_tenants()
    {
        using var acme = NotesDbContext.Create(Tenants.Acme);
        using var globex = NotesDbContext.Create(Tenants.Globex);

        Assert.Same(acme.Model, globex.Model);
    }

    [Fact]
    public void Refuses_a_DbContext_that_does_not_expose_its_tenant_isolation()
    {
        using var db = new NotIsolatedDbContext();

        var error = Assert.Throws<InvalidOperationException>(() => db.Model);

        Assert.Contains(nameof(ITenantIsolatedDbContext), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_queries_on_tenant_owned_rows_when_UseTenantIsolation_is_missing()
    {
        using var db = new NotConfiguredDbContext();

        var error = Assert.Throws<InvalidOperationException>(() => db.Set<NoteRow>().ToQueryString());

        Assert.Contains("UseTenantIsolation", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Cannot_be_combined_with_an_anonymous_query_filter()
    {
        using var db = new AnonymousFilterDbContext();

        Assert.Throws<InvalidOperationException>(() => db.Model);
    }

    private sealed class AnonymousFilterDbContext()
        : DbContext(
            new DbContextOptionsBuilder().UseSqlServer(
                "Server=unused").UseTenantIsolation().Options), ITenantIsolatedDbContext
    {
        public TenantIsolation TenantIsolation { get; } = new(new FixedTenantContext(Tenants.Acme));

        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<NoteRow>().IsTenantOwned().HasQueryFilter(n => n.Text != "deleted");
    }

    private sealed class NotIsolatedDbContext()
        : DbContext(new DbContextOptionsBuilder().UseSqlServer("Server=unused").UseTenantIsolation().Options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<NoteRow>().IsTenantOwned();
    }

    private sealed class NotConfiguredDbContext() : DbContext(
        new DbContextOptionsBuilder().UseSqlServer("Server=unused").Options), ITenantIsolatedDbContext
    {
        public TenantIsolation TenantIsolation { get; } = new(new FixedTenantContext(Tenants.Acme));

        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<NoteRow>().IsTenantOwned();
    }
}
