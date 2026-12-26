using Microsoft.EntityFrameworkCore;
using Moderato.MultiTenancy.EntityFrameworkCore.Tests.Fixtures;

namespace Moderato.MultiTenancy.EntityFrameworkCore.Tests;

/// <summary>
/// The global query filter reads the tenant of the DbContext that runs the query, not of the one that built the cached
/// model. The SQL is generated without a database; <see cref="IsolatingTenantData"/> runs it.
/// </summary>
public sealed class FilteringByTenant
{
    [Fact]
    public void Filters_every_query_on_a_tenant_owned_row_by_the_tenant_of_its_context()
    {
        using var acme = NotesDbContext.Create(Tenants.Acme);
        using var globex = NotesDbContext.Create(Tenants.Globex);

        var acmeSql = acme.Notes.ToQueryString();
        var globexSql = globex.Notes.ToQueryString();

        Assert.Contains("WHERE [n].[TenantId] = @", acmeSql, StringComparison.Ordinal);
        Assert.DoesNotContain(" OR ", acmeSql, StringComparison.Ordinal);   // sargable: no catch-all predicate
        Assert.Contains($"'{TestTenants.Acme}'", acmeSql, StringComparison.Ordinal);
        Assert.Contains($"'{TestTenants.Globex}'", globexSql, StringComparison.Ordinal);
    }

    [Fact]
    public void Filters_included_tenant_owned_rows_too()
    {
        using var db = NotesDbContext.Create(Tenants.Acme);

        var sql = db.Folders.Include(f => f.Notes).ThenInclude(n => n.Comments).ToQueryString();

        Assert.Contains("[n].[TenantId] = @", sql, StringComparison.Ordinal);
        Assert.Contains("[c].[TenantId] = @", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_queries_on_tenant_owned_rows_in_host_scope()
    {
        using var db = NotesDbContext.Create(tenantId: null);

        var error = Assert.Throws<InvalidOperationException>(() => db.Notes.ToQueryString());

        Assert.Contains("host scope", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Leaves_queries_on_global_rows_alone_in_host_scope()
    {
        using var db = NotesDbContext.Create(tenantId: null);

        Assert.DoesNotContain("TenantId", db.Folders.ToQueryString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Reads_every_tenant_only_during_host_maintenance()
    {
        using var db = NotesDbContext.Create(tenantId: null);

        using (db.TenantIsolation.BypassForHostMaintenance("Test: read all tenants"))
        {
            Assert.DoesNotContain("WHERE", db.Notes.ToQueryString(), StringComparison.Ordinal);
        }

        Assert.Throws<InvalidOperationException>(() => db.Notes.ToQueryString());
    }

    [Fact]
    public void Filters_raw_sql_composed_with_FromSql()
    {
        using var db = NotesDbContext.Create(Tenants.Acme);

        var sql = db.Notes.FromSql($"SELECT * FROM notes.Notes").ToQueryString();

        Assert.Contains("].[TenantId] = @ef_filter__", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_IgnoreQueryFilters_without_filter_names()
    {
        using var db = NotesDbContext.Create(Tenants.Acme);

        var error = Assert.Throws<InvalidOperationException>(
            () => db.Folders.IgnoreQueryFilters().Include(f => f.Notes).ToQueryString());

        Assert.Contains("BypassForHostMaintenance", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_IgnoreQueryFilters_naming_the_tenant_filter()
    {
        using var db = NotesDbContext.Create(Tenants.Acme);

        Assert.Throws<InvalidOperationException>(
            () => db.Notes.IgnoreQueryFilters([TenantOwnership.QueryFilterName]).ToQueryString());
    }

    [Fact]
    public void Allows_IgnoreQueryFilters_naming_other_filters_and_keeps_the_tenant_filter()
    {
        using var db = NotesDbContext.Create(Tenants.Acme);

        var sql = db.Notes.IgnoreQueryFilters(["SoftDelete"]).ToQueryString();

        Assert.Contains("[n].[TenantId] = @", sql, StringComparison.Ordinal);
    }
}
