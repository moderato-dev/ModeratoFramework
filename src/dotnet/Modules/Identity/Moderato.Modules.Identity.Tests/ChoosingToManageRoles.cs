using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.Tests;

public sealed class ChoosingToManageRoles
{
    [Fact]
    public async Task A_static_role_without_a_level_stops_the_start() =>
        Assert.Contains("Role 'teller' has no level", await StartErrorAsync(_ => { }), StringComparison.Ordinal);

    [Fact]
    public async Task Roles_from_claims_and_roles_managed_in_the_app_do_not_go_together() => Assert.Contains(
        "one role source",
        await StartErrorAsync(identity => identity.UseProviderManagedUsers(new Dictionary<string, string[]>())),
        StringComparison.Ordinal);

    [Fact]
    public async Task A_role_for_units_needs_to_know_where_the_units_are() => Assert.Contains(
        "AddUnitTree<TDbContext>()",
        await StartErrorAsync(identity => identity.AddRole("teller", RoleLevels.Unit)),
        StringComparison.Ordinal);

    [Fact]
    public void The_limit_of_roles_per_user_is_at_most_1000()
    {
        var roles = new ManagedRolesBuilder();

        Assert.Throws<ArgumentOutOfRangeException>(() => roles.LimitRolesPerUser(1001));
        Assert.Throws<ArgumentOutOfRangeException>(() => roles.AllowOwnRoles(RoleLevels.None));
        Assert.Throws<ArgumentOutOfRangeException>(() => roles.AllowOwnRoles(RoleLevels.ThisLevelOnly));
    }

    private static async Task<string> StartErrorAsync(Action<ModeratoIdentityBuilder> configure) =>
        (await Assert.ThrowsAsync<OptionsValidationException>(() => IdentityApp.StartAsync(
            configure,
            store: builder =>
            {
                builder.AddMessagingWithoutRelay();
                builder.AddIdentityModule(identity => identity
                    .UseSqlServer("Server=localhost;Database=none")
                    .UseUsersPerTenant()
                    .ManageRoles());
            }))).Message;
}
