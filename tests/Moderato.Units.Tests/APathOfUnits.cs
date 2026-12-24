using Moderato.Units.Primitives;

namespace Moderato.Units.Tests;

public sealed class APathOfUnits
{
    private static readonly UnitId WorkspaceId = UnitId.From(Guid.CreateVersion7());
    private static readonly UnitId ProjectId = UnitId.From(Guid.CreateVersion7());

    [Fact]
    public void Knows_every_unit_on_it()
    {
        var path = UnitPath.Of<Workspace>(WorkspaceId).Then<Project>(ProjectId);

        Assert.Equal(WorkspaceId, path.Find<Workspace>());
        Assert.Equal(ProjectId, path.Find<Project>());
        Assert.Null(path.Find<Location>());
    }

    [Fact]
    public void Starts_at_the_highest_level()
    {
        var error = Assert.Throws<ArgumentException>(() => UnitPath.Of<Project>(ProjectId));

        Assert.Contains("Workspace", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_an_empty_id()
    {
        Assert.Throws<ArgumentException>(() => UnitPath.Of<Workspace>(default));
        Assert.Throws<ArgumentException>(() => UnitPath.Of<Workspace>(WorkspaceId).Then<Project>(default));
    }

    [Fact]
    public void Lists_the_levels_above_a_unit_type_nearest_first()
    {
        Assert.Equal([typeof(Project), typeof(Workspace)], UnitTypes.Above(typeof(Phase)));
        Assert.Empty(UnitTypes.Above(typeof(Workspace)));
    }

    [Fact]
    public void Refuses_unit_types_in_a_circle() =>
        Assert.Throws<InvalidOperationException>(() => UnitTypes.Above(typeof(Hen)));
}
