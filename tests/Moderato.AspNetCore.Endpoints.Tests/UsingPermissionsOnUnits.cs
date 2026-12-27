using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.AspNetCore.Endpoints.Tests;

public sealed class UsingPermissionsOnUnits
{
    private const string Read = "board.items.read";
    private const string ManageTenants = "tenants.manage";

    [Theory]
    [InlineData(Read, true)]
    [InlineData("board.items.delete", false)]
    public async Task A_permission_of_the_user_counts_for_every_unit(string permission, bool isEverywhere)
    {
        var visible = await VisibleAsync(permission, user => user.Set("user-1", SignedIn("permission")));

        Assert.Equal((isEverywhere, !isEverywhere), (visible.IsEverywhere, visible.IsNone));
    }

    [Theory]
    [InlineData("scope", true)]
    [InlineData("permission", false)]
    public async Task The_claim_type_of_the_app_decides(string claimType, bool isEverywhere)
    {
        var visible = await VisibleAsync(
            Read,
            user => user.Set("user-1", SignedIn(claimType)),
            options => options.ClaimType = "scope");

        Assert.Equal(isEverywhere, visible.IsEverywhere);
    }

    [Theory]
    [InlineData(Read, true)]
    [InlineData(ManageTenants, false)]
    public async Task A_system_actor_sees_every_unit_except_to_manage_tenants(string permission, bool isEverywhere)
    {
        var visible = await VisibleAsync(permission, user => user.RunAsSystem("job:nightly"));

        Assert.Equal((isEverywhere, !isEverywhere), (visible.IsEverywhere, visible.IsNone));
    }

    [Fact]
    public async Task An_identity_that_is_not_signed_in_sees_no_unit()
    {
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity([new Claim("permission", Read)]));

        var visible = await VisibleAsync(Read, user => user.Set("user-1", anonymous));

        Assert.True(visible.IsNone);
    }

    [Fact]
    public async Task An_app_that_does_not_say_where_its_units_are_gets_a_clear_error()
    {
        await using var services = new ServiceCollection().AddPermissions(Read).BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<IUnitAccess>()
                .GetAsync(Read, TestContext.Current.CancellationToken).AsTask());

        Assert.Contains("AddUnitTree<TDbContext>()", error.Message, StringComparison.Ordinal);
    }

    private static ClaimsPrincipal SignedIn(string claimType) =>
        new(new ClaimsIdentity([new Claim(claimType, Read)], "test"));

    private static async Task<VisibleUnits> VisibleAsync(
        string permission,
        Action<CurrentUserAccessor> signIn,
        Action<PermissionOptions>? configure = null)
    {
        await using var services = new ServiceCollection()
            .AddModeratoContext()
            .AddPermissions(Read, ManageTenants)
            .Configure(configure ?? (_ => { }))
            .AddSingleton<IUnitTree>(new OneWorkspace())
            .BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        signIn(scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>());
        return await scope.ServiceProvider.GetRequiredService<IUnitAccess>()
            .GetAsync(permission, TestContext.Current.CancellationToken);
    }

    private sealed class OneWorkspace : IUnitTree
    {
        private static readonly UnitTree Tree = new(
            [new UnitNode(typeof(Workspace), UnitId.From(Guid.CreateVersion7()), ParentId: null)]);

        public ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken) => ValueTask.FromResult(Tree);

        public UnitTree GetNow() => Tree;

        public void Evict()
        {
        }
    }
}

public sealed class Workspace(
    UnitId id,
    UnitSlug slug,
    string name
) : Unit(id, slug, name);
