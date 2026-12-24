using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Units.Tests.Fixtures;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class IsolatingUnitData(
    BoardDatabase database
) : IClassFixture<BoardDatabase>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private BoardDbContext In(UnitPath? unit) => BoardDbContext.Create(unit, database.Database.ConnectionString);

    private async Task<TRow> AddAsync<TRow>(UnitPath unit, TRow row)
        where TRow : class
    {
        await using var db = In(unit);
        db.Add(row);
        await db.SaveChangesAsync(Cancellation);
        return row;
    }

    [Fact]
    public async Task Another_unit_neither_reads_changes_nor_deletes_a_row()
    {
        var item = await AddAsync(TestUnits.InStudio, new Item { Text = "Studio" });
        await using var website = In(TestUnits.InWebsite);

        Assert.Null(await website.Items.FindAsync([item.Id], Cancellation));
        Assert.Equal(
            0,
            await website.Items.Where(i => i.Id == item.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(i => i.Text, "Taken"), Cancellation));
        Assert.Equal(0, await website.Items.Where(i => i.Id == item.Id).ExecuteDeleteAsync(Cancellation));

        await using var studio = In(TestUnits.InStudio);
        Assert.Equal("Studio", (await studio.Items.SingleAsync(i => i.Id == item.Id, Cancellation)).Text);
    }

    [Fact]
    public async Task The_own_unit_changes_and_deletes_its_row()
    {
        var item = await AddAsync(TestUnits.InStudio, new Item { Text = "Draft" });
        await using var studio = In(TestUnits.InStudio);
        var stored = await studio.Items.SingleAsync(i => i.Id == item.Id, Cancellation);

        stored.Text = "Final";
        await studio.SaveChangesAsync(Cancellation);
        studio.Remove(stored);
        await studio.SaveChangesAsync(Cancellation);

        Assert.False(await studio.Items.AnyAsync(i => i.Id == item.Id, Cancellation));
    }

    [Fact]
    public async Task Rows_of_a_higher_unit_show_in_every_unit_below_it()
    {
        var rule = await AddAsync(TestUnits.InCore, new RoutingRule { Text = "To the desk" });
        await using var studio = In(TestUnits.InStudio);
        await using var website = In(TestUnits.InWebsite);

        Assert.True(await studio.RoutingRules.AnyAsync(r => r.Id == rule.Id, Cancellation));
        Assert.True(await website.RoutingRules.AnyAsync(r => r.Id == rule.Id, Cancellation));
    }

    [Fact]
    public async Task The_database_refuses_a_higher_unit_that_is_not_the_parent()
    {
        var elsewhere = UnitId.From(Guid.CreateVersion7());
        await using (var db = In(unit: null))
        {
            db.Add(new Workspace { Id = elsewhere });
            await db.SaveChangesAsync(Cancellation);
        }

        await AddAsync(TestUnits.InStudio, new Report());
        var wrong = UnitPath.Of<Workspace>(elsewhere).Then<Project>(TestUnits.Studio);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(wrong, new Report()));

        Assert.Equal(547, Assert.IsType<SqlException>(error.InnerException).Number);
    }

    [Fact]
    public async Task A_row_stays_editable_after_its_unit_moved_below_another_one()
    {
        var item = await AddAsync(TestUnits.InStudio, new Item { Text = "Before" });
        var movedTo = UnitPath.Of<Workspace>(UnitId.From(Guid.CreateVersion7())).Then<Project>(TestUnits.Studio);
        await using var db = In(movedTo);

        (await db.Items.SingleAsync(i => i.Id == item.Id, Cancellation)).Text = "After";

        Assert.Equal(1, await db.SaveChangesAsync(Cancellation));
    }

    [Fact]
    public async Task A_list_over_a_workspace_holds_the_rows_of_the_visible_projects_only()
    {
        var studio = await AddAsync(TestUnits.InStudio, new Item { Text = "Studio" });
        var website = await AddAsync(TestUnits.InWebsite, new Item { Text = "Website" });
        long[] both = [studio.Id, website.Id];

        Assert.Equal(both, await ReadAsync(VisibleUnits.Everywhere(TestUnits.Tree)));
        Assert.Equal(both, await ReadAsync(VisibleUnits.Of(TestUnits.Tree, [TestUnits.Core])));
        Assert.Equal([website.Id], await ReadAsync(VisibleUnits.Of(TestUnits.Tree, [TestUnits.Website])));
        Assert.Empty(await ReadAsync(VisibleUnits.Of(TestUnits.Tree, [], TestUnits.Core)));

        async Task<List<long>> ReadAsync(VisibleUnits visible)
        {
            await using var core = In(TestUnits.InCore);
            return await core.Items.AcrossUnits(visible.Below<Workspace>())
                .Where(item => both.Contains(item.Id))
                .OrderBy(item => item.Id)
                .Select(item => item.Id)
                .ToListAsync(Cancellation);
        }
    }
}
