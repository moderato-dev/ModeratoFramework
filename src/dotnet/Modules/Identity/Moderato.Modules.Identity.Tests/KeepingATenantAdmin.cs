using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class KeepingATenantAdmin(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    [Fact]
    public async Task The_last_admin_cannot_be_removed_disabled_or_deleted_and_a_second_one_can()
    {
        await using var app = await StartAsync();
        using var first = await app.SignInAsync("last-first", TestTenants.Acme, "admin");

        using var deputy = await app.SignInAsync("last-deputy");
        var own = await first.CreateAsync(
            "Deputy",
            [.. IdentityPermissions.All, IdentityApp.ReadAccounts, IdentityApp.OpenAccounts]);
        using var given = await first.AssignAsync(deputy.Id, own.Role);
        await app.SignInAgainAsync(deputy);

        using var removed = await first.RemoveAsync(first.Id, "admin");
        using var disabled = await deputy.SwitchUserAsync(first.Id, "disable");
        await using var scope = InAcme(app);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var user = (await users.FindByIdAsync(first.Id.ToString()))!;
        await Assert.ThrowsAsync<LastTenantAdminException>(() => users.DeleteAsync(user));

        await removed.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.last-tenant-admin");
        await disabled.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.last-tenant-admin");
        Assert.Equal(["admin"], await first.RolesOfAsync(first.Id));

        using var second = await app.SignInAsync("last-second", TestTenants.Acme, "admin");
        using var allowed = await second.SwitchUserAsync(first.Id, "disable");
        using var lastEnabled = await second.RemoveAsync(second.Id, "admin");

        await allowed.AssertStatusAsync(HttpStatusCode.NoContent);
        await lastEnabled.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.last-tenant-admin");
        using var restored = await second.SwitchUserAsync(first.Id, "enable");
        await restored.AssertStatusAsync(HttpStatusCode.NoContent);
        using var back = await app.SignInAsync("last-first", TestTenants.Acme);
        using var swapped = await back.RemoveAsync(second.Id, "admin");
        await swapped.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Two_admins_who_give_up_the_role_at_the_same_moment_leave_one()
    {
        await using var app = await StartAsync();
        using var one = await app.SignInAsync("race-one", TestTenants.Globex, "admin");
        using var two = await app.SignInAsync("race-two", TestTenants.Globex, "admin");

        var responses = await Task.WhenAll(one.RemoveAsync(one.Id, "admin"), two.RemoveAsync(two.Id, "admin"));

        Assert.Equal(
            [HttpStatusCode.NoContent, HttpStatusCode.UnprocessableEntity],
            responses.Select(response => response.StatusCode).Order());
        Array.ForEach(responses, response => response.Dispose());
    }

    private Task<RolesApp> StartAsync() => RolesApp.StartAsync(database.Database.ConnectionString);

    private static AsyncServiceScope InAcme(RolesApp app)
    {
        var scope = app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(TestTenants.Acme, null));
        return scope;
    }
}
