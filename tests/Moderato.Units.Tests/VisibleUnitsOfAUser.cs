using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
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

    [Theory]
    [InlineData("board.items.read", true)]
    [InlineData("board.items.delete", false)]
    public async Task Without_managed_roles_a_permission_counts_for_every_unit(string permission, bool isEverywhere)
    {
        await using var services = new ServiceCollection()
            .AddModeratoUnits()
            .AddSingleton<IUnitTree>(new FixedTree())
            .BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(
            "user-1",
            new ClaimsPrincipal(
                new ClaimsIdentity([new Claim("permission", "board.items.read")], "test")));

        var visible = await scope.ServiceProvider.GetRequiredService<IUnitAccess>()
            .GetAsync(permission, TestContext.Current.CancellationToken);

        Assert.Equal((isEverywhere, !isEverywhere), (visible.IsEverywhere, visible.IsNone));
    }

    [Fact]
    public async Task An_app_that_does_not_say_where_its_units_are_gets_a_clear_error()
    {
        await using var services = new ServiceCollection().AddModeratoUnits().BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<IUnitAccess>()
                .GetAsync("board.items.read", TestContext.Current.CancellationToken).AsTask());

        Assert.Contains("AddUnitTree<TDbContext>()", error.Message, StringComparison.Ordinal);
    }

    private sealed class FixedTree : IUnitTree
    {
        public ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken) => ValueTask.FromResult(Tree);

        public void Evict()
        {
        }
    }
}
