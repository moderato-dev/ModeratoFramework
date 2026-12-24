using Moderato.EntityFrameworkCore.Units.Tests.Fixtures;
using Moderato.Units;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units.Tests;

public sealed class GuardingUnitWrites
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static async Task RefusesAsync(UnitPath? unit, Action<BoardDbContext> change)
    {
        await using var db = BoardDbContext.Create(unit);
        change(db);

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Cancellation));
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    private static void Attach(BoardDbContext db, Item item, UnitId owner)
    {
        db.Attach(item);
        var key = db.Entry(item).Property<UnitId>("ProjectId");
        key.CurrentValue = owner;
        key.OriginalValue = owner;
    }

    [Fact]
    public Task Refuses_to_insert_without_a_unit() => RefusesAsync(null, db => db.Add(new Item()));

    [Fact]
    public Task Refuses_to_insert_for_another_unit() => RefusesAsync(TestUnits.InStudio, db =>
    {
        var item = new Item();
        db.Add(item);
        db.Entry(item).Property("ProjectId").CurrentValue = TestUnits.Website;
    });

    [Fact]
    public Task Refuses_to_update_a_row_of_another_unit() => RefusesAsync(TestUnits.InStudio, db =>
    {
        var item = new Item { Id = 1 };
        Attach(db, item, TestUnits.Website);
        item.Text = "Mine now";
    });

    [Fact]
    public Task Refuses_to_delete_a_row_of_another_unit() => RefusesAsync(TestUnits.InStudio, db =>
    {
        var item = new Item { Id = 1 };
        Attach(db, item, TestUnits.Website);
        db.Remove(item);
    });

    [Fact]
    public Task Refuses_a_row_whose_unit_is_unknown() =>
        RefusesAsync(TestUnits.InStudio, db => db.Update(new Item { Id = 1 }));

    [Fact]
    public Task Refuses_to_move_a_row_to_another_unit() => RefusesAsync(TestUnits.InStudio, db =>
    {
        var item = new Item { Id = 1 };
        Attach(db, item, TestUnits.Studio);
        db.Entry(item).Property("ProjectId").CurrentValue = TestUnits.Website;
    });
}
