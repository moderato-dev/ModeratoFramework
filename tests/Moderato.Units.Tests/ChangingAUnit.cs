using Microsoft.Extensions.Time.Testing;
using Moderato.Units.Primitives;

namespace Moderato.Units.Tests;

public sealed class ChangingAUnit
{
    private readonly FakeTimeProvider _time = new();

    private Workspace NewWorkspace() => new(UnitId.New(_time), UnitSlug.From("core"), "Core");

    [Fact]
    public void A_rename_changes_the_slug_and_the_name_without_the_spaces_around_it()
    {
        var workspace = NewWorkspace();

        var renamed = workspace.Rename(UnitSlug.From("engine"), " Engine ");

        Assert.True(renamed.IsSuccess);
        Assert.Equal(("engine", "Engine"), (workspace.Slug.Value, workspace.Name));
    }

    [Theory]
    [InlineData(" ")]
    [InlineData(129)]
    public void A_name_is_not_empty_and_not_too_long(object value)
    {
        var workspace = NewWorkspace();
        var name = value is int length ? new string('a', length) : (string)value;

        var renamed = workspace.Rename(UnitSlug.From("engine"), name);

        Assert.True(renamed.Error is InvalidUnitNameError);
        Assert.Equal("core", workspace.Slug.Value);
    }

    [Fact]
    public void An_archived_unit_is_renamed_after_its_restore_only()
    {
        var workspace = NewWorkspace();
        Assert.True(workspace.Archive(_time).IsSuccess);

        var refused = workspace.Rename(workspace.Slug, "Engine");
        var restored = workspace.Restore();

        Assert.True(refused.Error is UnitArchivedError);
        Assert.True(restored.IsSuccess);
        Assert.False(workspace.IsArchived);
        Assert.True(workspace.Rename(workspace.Slug, "Engine").IsSuccess);
    }

    [Fact]
    public void Archiving_again_keeps_the_first_moment()
    {
        var workspace = NewWorkspace();
        var first = _time.GetUtcNow();
        Assert.True(workspace.Archive(_time).IsSuccess);
        _time.Advance(TimeSpan.FromDays(1));

        Assert.True(workspace.Archive(_time).IsSuccess);

        Assert.Equal(first, workspace.ArchivedAt);
    }
}
