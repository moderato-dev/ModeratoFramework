using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Units.Tests;

public sealed class VisibleUnitsOfAUser
{
    private static readonly UnitId Core = NewId();
    private static readonly UnitId Studio = NewId();
    private static readonly UnitId Design = NewId();
    private static readonly UnitId Sales = NewId();

    private static readonly UnitTree Tree = new(
    [
        new UnitNode(typeof(Phase), Design, Studio),
        new UnitNode(typeof(Project), Studio, Core),
        new UnitNode(typeof(Workspace), Core, ParentId: null),
        new UnitNode(typeof(Workspace), Sales, ParentId: null),
    ]);

    private static UnitId NewId() => UnitId.From(Guid.CreateVersion7());

    [Fact]
    public void A_role_on_a_unit_counts_for_every_unit_below_it()
    {
        var visible = VisibleUnits.Of(Tree, [Studio]);

        Assert.True(visible.Contains(Studio));
        Assert.True(visible.ContainsWithBelow(Design));
        Assert.False(visible.Contains(Core));
        Assert.False(visible.Contains(Sales));
    }

    [Fact]
    public void A_role_for_this_level_only_stops_at_its_unit()
    {
        var visible = VisibleUnits.Of(Tree, [], Studio);

        Assert.True(visible.Contains(Studio));
        Assert.False(visible.ContainsWithBelow(Studio));
        Assert.False(visible.Contains(Design));
    }

    [Fact]
    public void A_unit_that_does_not_exist_here_is_never_visible()
    {
        var elsewhere = NewId();

        Assert.False(VisibleUnits.Everywhere(Tree).Contains(elsewhere));
        Assert.True(VisibleUnits.Everywhere(Tree).Contains(Design));
        Assert.True(VisibleUnits.Of(Tree, [elsewhere], elsewhere).IsNone);
    }
}
