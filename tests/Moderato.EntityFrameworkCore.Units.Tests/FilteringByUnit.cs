using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Units.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Units.Tests;

public sealed class FilteringByUnit
{
    [Fact]
    public void Filters_by_the_unit_of_the_context_that_runs_the_query()
    {
        using var studio = BoardDbContext.Create(TestUnits.InStudio);
        using var website = BoardDbContext.Create(TestUnits.InWebsite);

        var studioSql = studio.Items.ToQueryString();
        var websiteSql = website.Items.ToQueryString();

        Assert.Same(studio.Model, website.Model);
        Assert.Contains("[ProjectId] = @", studioSql, StringComparison.Ordinal);
        Assert.Contains($"'{TestUnits.Studio}'", studioSql, StringComparison.Ordinal);
        Assert.Contains($"'{TestUnits.Website}'", websiteSql, StringComparison.Ordinal);
    }

    [Fact]
    public void Filters_each_entity_of_one_query_on_its_own_level()
    {
        using var db = BoardDbContext.Create(TestUnits.InStudio);

        var sql = db.RoutingRules.Include(rule => rule.Items).ToQueryString();

        Assert.Contains("[r].[WorkspaceId] = @", sql, StringComparison.Ordinal);
        Assert.Contains("[ProjectId] = @", sql, StringComparison.Ordinal);
        Assert.Contains($"'{TestUnits.Core}'", sql, StringComparison.Ordinal);
        Assert.Contains($"'{TestUnits.Studio}'", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Filters_by_tenant_and_unit_together()
    {
        using var db = TenantBoardDbContext.Create(TestUnits.Acme, TestUnits.InStudio);

        var sql = db.Items.ToQueryString();

        Assert.Contains("[i].[TenantId] = @", sql, StringComparison.Ordinal);
        Assert.Contains("[i].[ProjectId] = @", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Keeps_the_unit_filter_during_host_maintenance()
    {
        using var db = TenantBoardDbContext.Create(tenantId: null, unit: null);
        using var maintenance = db.TenantIsolation.BypassForHostMaintenance("Test: every tenant");

        Assert.Throws<InvalidOperationException>(() => db.Items.ToQueryString());
    }

    [Fact]
    public void Refuses_rows_of_a_lower_level_than_the_scope()
    {
        using var db = BoardDbContext.Create(TestUnits.InCore);

        var error = Assert.Throws<InvalidOperationException>(() => db.Items.ToQueryString());

        Assert.Contains("Rows of a Project", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("[WorkspaceId] = @", db.RoutingRules.ToQueryString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Leaves_shared_rows_alone_without_a_unit()
    {
        using var db = BoardDbContext.Create(unit: null);

        Assert.DoesNotContain("WHERE", db.Holidays.ToQueryString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_to_ignore_the_unit_filter()
    {
        using var db = BoardDbContext.Create(TestUnits.InStudio);

        Assert.Throws<InvalidOperationException>(() => db.Items.IgnoreQueryFilters().ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => db.Items.IgnoreQueryFilters([UnitOwnership.QueryFilterName]).ToQueryString());
        Assert.Contains(
            "[ProjectId] = @",
            db.Items.IgnoreQueryFilters(["SoftDelete"]).ToQueryString(),
            StringComparison.Ordinal);
    }
}
