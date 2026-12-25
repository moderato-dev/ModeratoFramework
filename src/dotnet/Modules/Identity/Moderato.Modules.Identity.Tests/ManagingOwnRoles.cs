using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Context;
using Moderato.Modules.Identity.Contracts;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ManagingOwnRoles(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    [Fact]
    public async Task An_own_role_gives_exactly_its_permissions_from_the_next_request()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("own-admin", roles: "admin");
        using var user = await app.SignInAsync("own-user");
        var role = await admin.CreateAsync("Counter", IdentityApp.ReadAccounts);

        using var assigned = await admin.AssignAsync(user.Id, role.Role);
        await app.SignInAgainAsync(user);
        var before = await user.MayOpenAccountsAsync();
        using var edited = await admin.EditAsync(role, "Counter", IdentityApp.OpenAccounts);
        var after = await user.MayOpenAccountsAsync();
        using var removed = await admin.RemoveAsync(user.Id, role.Role);
        await app.SignInAgainAsync(user);

        Assert.Equal(HttpStatusCode.NoContent, assigned.StatusCode);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal((false, true, false), (before, after, await user.MayOpenAccountsAsync()));
    }

    [Fact]
    public async Task A_permission_the_app_does_not_know_is_refused()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("unknown-admin", roles: "admin");

        using var response = await admin.TryCreateAsync("Unknown", "banking.accounts.burn");

        await response.AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Nobody_puts_a_permission_in_a_role_that_they_do_not_have()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("held-admin", roles: "admin");
        using var helper = await app.SignInAsync("held-helper", roles: "helper");
        var opener = await admin.CreateAsync("Opener", IdentityApp.OpenAccounts);
        var reader = await helper.CreateAsync("Reader", IdentityApp.ReadAccounts);

        using var created = await helper.TryCreateAsync("Trick", IdentityApp.OpenAccounts);
        using var copied = await helper.TryCopyAsync("teller", "Trick");
        using var edited = await helper.EditAsync(reader, "Reader", IdentityApp.OpenAccounts);
        using var assigned = await helper.AssignAsync(helper.Id, opener.Role);
        using var madeDefault = await helper.PostAsync(opener.Role, "default", new { confirmedUsers = 0 });
        using var renamed = await helper.EditAsync(opener, "Opens accounts", IdentityApp.OpenAccounts);

        foreach (var refused in new[] { created, copied, edited, assigned, madeDefault })
            await refused.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.permissions-not-held");
        await renamed.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_system_actor_has_every_declared_permission_without_a_role()
    {
        await using var app = await StartAsync();
        await using var scope = app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(TestTenants.Acme, null));
        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().RunAsSystem(SystemActors.Job("import"));

        var access = await scope.ServiceProvider.GetRequiredService<IAccessResolver>().GetAsync(
            TestContext.Current.CancellationToken);

        Assert.True(access.Has(IdentityApp.OpenAccounts));
        Assert.True(access.Has(IdentityApp.OpenAccounts, UnitId.From(RolesApp.Unit)));
        Assert.False(access.Has("banking.accounts.burn"));
    }

    [Fact]
    public async Task A_copy_of_a_static_role_can_be_changed_the_static_role_cannot()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("copy-admin", roles: "admin");
        var teller = await admin.GetAsync("teller");

        var copy = await admin.CopyAsync("teller", "Teller plus");
        using var edited = await admin.EditAsync(teller, "Teller", IdentityApp.ReadAccounts);
        using var deleted = await admin.DeleteAsync("teller");

        Assert.Equal((false, teller.Permissions.Count), (copy.IsStatic, copy.Permissions.Count));
        await edited.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.role-read-only");
        await deleted.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.role-read-only");
    }

    [Fact]
    public async Task A_name_is_used_once_within_a_tenant_and_a_stale_change_is_refused()
    {
        await using var app = await StartAsync();
        using var acme = await app.SignInAsync("name-admin", roles: "admin");
        using var globex = await app.SignInAsync("name-admin", TestTenants.Globex, "admin");
        var role = await acme.CreateAsync("Unique");
        await globex.CreateAsync("Unique");

        using var twice = await acme.TryCreateAsync("unique");
        using var ofStatic = await acme.TryCreateAsync("Teller");
        using var first = await acme.EditAsync(role, "Unique 2");
        using var stale = await acme.EditAsync(role, "Unique 3");

        var problem = await twice.AssertProblemAsync(HttpStatusCode.Conflict, "identity.role-name-taken");
        Assert.Contains("\"field\":\"Name\"", problem.Extensions["fieldErrors"]?.ToString(), StringComparison.Ordinal);
        await ofStatic.AssertProblemAsync(HttpStatusCode.Conflict, "identity.role-name-taken");
        await first.AssertStatusAsync(HttpStatusCode.OK);
        await stale.AssertStatusAsync(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task A_deleted_role_is_taken_from_its_users()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("delete-admin", roles: "admin");
        using var user = await app.SignInAsync("delete-user", roles: "auditor");
        var role = await admin.CreateAsync("Temporary", IdentityApp.OpenAccounts);
        using var assigned = await admin.AssignAsync(user.Id, role.Role);
        using var onUnit = await admin.AssignAsync(user.Id, role.Role, RolesApp.Unit);

        using var deleted = await admin.DeleteAsync(role.Role);

        await deleted.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(["auditor"], await admin.RolesOfAsync(user.Id));
        Assert.False(await user.MayOpenAccountsAsync());
    }

    [Fact]
    public async Task A_role_of_another_tenant_or_of_the_platform_does_not_exist_here()
    {
        await using var app = await StartAsync();
        using var acme = await app.SignInAsync("isolated-admin", roles: "admin");
        using var globex = await app.SignInAsync("isolated-admin", TestTenants.Globex, "admin");
        var role = await acme.CreateAsync("Only Acme");

        using var assigned = await globex.AssignAsync(globex.Id, role.Role);
        using var otherUser = await globex.AssignAsync(acme.Id, "teller");
        using var platform = await acme.AssignAsync(acme.Id, "operator");

        await assigned.AssertProblemAsync(HttpStatusCode.NotFound, "identity.role-not-found");
        await otherUser.AssertProblemAsync(HttpStatusCode.NotFound, "identity.user-not-found");
        await platform.AssertProblemAsync(HttpStatusCode.NotFound, "identity.role-not-found");
        Assert.DoesNotContain(
            (await globex.ListAsync()).Roles,
            other => other.Role == role.Role || other.Role == "operator");
    }

    private Task<RolesApp> StartAsync() => RolesApp.StartAsync(database.Database.ConnectionString);
}
