using Microsoft.EntityFrameworkCore;
using Moderato.Units.Abstractions;
using Moderato.Units.EntityFrameworkCore.Tests.Fixtures;
using Moderato.Units.Primitives;

namespace Moderato.Units.EntityFrameworkCore.Tests;

public sealed class ListingRowsAcrossUnits
{
    private static readonly VisibleUnits Everywhere = VisibleUnits.Everywhere(TestUnits.Tree);

    [Fact]
    public void A_stored_higher_unit_is_one_key_and_the_visible_units_are_in_lists()
    {
        using var db = BoardDbContext.Create(TestUnits.InCore);
        var visible = VisibleUnits.Of(TestUnits.Tree, [TestUnits.Studio], TestUnits.Website);

        var all = db.Reports.AcrossUnits(Everywhere.Below<Workspace>()).ToQueryString();
        var some = db.Reports.AcrossUnits(visible.Below<Workspace>()).ToQueryString();

        Assert.Contains("WHERE [r].[WorkspaceId] = @", all, StringComparison.Ordinal);
        Assert.DoesNotContain("ProjectId] =", all, StringComparison.Ordinal);
        Assert.Contains("[r].[WorkspaceId] = @", some, StringComparison.Ordinal);
        Assert.Contains("[r].[ProjectId] IN (", some, StringComparison.Ordinal);
        Assert.DoesNotContain("EXISTS", some, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_stored_higher_unit_it_becomes_the_units_below()
    {
        using var db = BoardDbContext.Create(TestUnits.InCore);

        var sql = db.Items.AcrossUnits(Everywhere.Below<Workspace>()).ToQueryString();

        Assert.Contains("[i].[ProjectId] IN (", sql, StringComparison.Ordinal);
        Assert.Contains($"'{TestUnits.Studio}'", sql, StringComparison.Ordinal);
        Assert.Contains($"'{TestUnits.Website}'", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void More_than_1000_units_below_need_the_higher_unit_on_the_row()
    {
        var tree = new UnitTree(
        [
            new UnitNode(typeof(Workspace), TestUnits.Core, ParentId: null),
            .. Enumerable.Range(0, 1001).Select(
                _ => new UnitNode(typeof(Project), UnitId.From(Guid.CreateVersion7()), TestUnits.Core)),
        ]);
        using var db = BoardDbContext.Create(TestUnits.InCore);
        var visible = VisibleUnits.Everywhere(tree).Below<Workspace>();

        var error = Assert.Throws<InvalidOperationException>(() => db.Items.AcrossUnits(visible));

        Assert.Contains("WithHigherUnitsUpTo<Workspace>()", error.Message, StringComparison.Ordinal);
        Assert.Contains("[WorkspaceId] = @", db.Reports.AcrossUnits(visible).ToQueryString(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_user_without_the_permission_gets_nothing()
    {
        using var db = BoardDbContext.Create(TestUnits.InCore);
        var nowhere = VisibleUnits.Of(TestUnits.Tree, []);

        Assert.Contains(
            "0 = 1",
            db.Reports.AcrossUnits(nowhere.Below<Workspace>()).ToQueryString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void The_whole_tenant_keeps_the_tenant_filter()
    {
        using var db = TenantBoardDbContext.Create(TestUnits.Acme, unit: null);

        var sql = db.Items.AcrossUnits(Everywhere).ToQueryString();

        Assert.Contains("WHERE [i].[TenantId] = @", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("ProjectId] =", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Inside_a_unit_a_list_never_covers_the_whole_tenant()
    {
        using var db = BoardDbContext.Create(TestUnits.InCore);

        var error = Assert.Throws<InvalidOperationException>(() => db.Items.AcrossUnits(Everywhere));

        Assert.Contains("Below<TUnit>()", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_list_below_a_unit_needs_a_scope_in_that_unit_and_a_lower_owner()
    {
        using var nowhere = BoardDbContext.Create(unit: null);
        using var core = BoardDbContext.Create(TestUnits.InCore);

        Assert.Throws<InvalidOperationException>(() => nowhere.Items.AcrossUnits(Everywhere.Below<Workspace>()));
        Assert.Throws<InvalidOperationException>(() => core.RoutingRules.AcrossUnits(Everywhere.Below<Workspace>()));
        Assert.Throws<InvalidOperationException>(() => core.Holidays.AcrossUnits(Everywhere.Below<Workspace>()));
    }

    [Fact]
    public void Other_entities_in_the_query_keep_their_own_filter()
    {
        using var db = BoardDbContext.Create(TestUnits.InCore);
        var items = db.Items.AcrossUnits(Everywhere.Below<Workspace>());

        var sql = items
            .Join(db.RoutingRules, item => item.RuleId, rule => rule.Id, (item, rule) => new { item.Id, rule.Text })
            .ToQueryString();
        var error = Assert.Throws<InvalidOperationException>(
            () => items.Select(item => new { item.Id, Reports = db.Reports.Count() }).ToQueryString());

        Assert.Contains("[r].[WorkspaceId] = @", sql, StringComparison.Ordinal);
        Assert.Contains("Rows of a Project", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_same_rows_a_second_time_in_the_query_are_refused()
    {
        using var db = BoardDbContext.Create(TestUnits.InCore);
        var items = db.Items.AcrossUnits(Everywhere.Below<Workspace>());

        Assert.Throws<InvalidOperationException>(
            () => items.Where(item => db.Items.Any(other => other.Id > item.Id)).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => items.Join(
                    db.RoutingRules.Include(rule => rule.Items),
                    item => item.RuleId,
                    rule => rule.Id,
                    (item, rule) => rule)
                .ToQueryString());
    }

    [Fact]
    public async Task Rows_of_several_units_are_read_never_changed_in_one_go()
    {
        await using var db = BoardDbContext.Create(TestUnits.InCore);
        var items = db.Items.AcrossUnits(Everywhere.Below<Workspace>());

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => items.ExecuteDeleteAsync(TestContext.Current.CancellationToken));

        Assert.Contains("ExecuteDelete", error.Message, StringComparison.Ordinal);
    }
}
