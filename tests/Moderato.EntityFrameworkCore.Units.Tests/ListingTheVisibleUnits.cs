using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Units.Tests.Fixtures;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units.Tests;

public sealed class ListingTheVisibleUnits
{
    private static string Sql<TUnit>(VisibleUnits visible)
        where TUnit : Unit
    {
        using var db = BoardDbContext.Create(unit: null);
        return db.Set<TUnit>().WhereVisible(visible).ToQueryString();
    }

    [Fact]
    public void A_user_with_the_permission_everywhere_gets_no_filter() =>
        Assert.DoesNotContain(
            "WHERE",
            Sql<Project>(VisibleUnits.Everywhere(TestUnits.Tree)),
            StringComparison.Ordinal);

    [Fact]
    public void A_role_on_a_workspace_shows_its_projects()
    {
        var sql = Sql<Project>(VisibleUnits.Of(TestUnits.Tree, [TestUnits.Core]));

        Assert.Contains("[ParentId] = @", sql, StringComparison.Ordinal);
        Assert.Contains($"'{TestUnits.Core}'", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void A_role_for_this_level_only_does_not_show_the_projects_of_the_workspace()
    {
        var visible = VisibleUnits.Of(TestUnits.Tree, [], TestUnits.Core);

        Assert.Contains("[Id] = @", Sql<Workspace>(visible), StringComparison.Ordinal);
        Assert.Contains("WHERE 0 = 1", Sql<Project>(visible), StringComparison.Ordinal);
    }

    [Fact]
    public void A_role_on_one_project_shows_that_project_only()
    {
        var visible = VisibleUnits.Of(TestUnits.Tree, [TestUnits.Studio]);

        Assert.Contains("[Id] = @", Sql<Project>(visible), StringComparison.Ordinal);
        Assert.Contains("WHERE 0 = 1", Sql<Workspace>(visible), StringComparison.Ordinal);
    }
}
