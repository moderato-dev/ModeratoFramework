using System.Net;
using Moderato.AspNetCore.Identity.Tests;

namespace Moderato.Modules.Identity.Tests;

// A database per test: the number of users counts.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MakingARoleDefault(
    TestSqlServer sqlServer
) : IAsyncLifetime
{
    private readonly PerTenantIdentityDatabase _database = new(sqlServer);

    public ValueTask InitializeAsync() => _database.InitializeAsync();

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task Existing_users_get_it_after_confirmation_of_their_number_and_new_users_at_once()
    {
        await using var app = await RolesApp.StartAsync(_database.Database.ConnectionString);
        using var admin = await app.SignInAsync("admin", roles: "admin");
        using var user = await app.SignInAsync("user", roles: "teller");
        using var other = await app.SignInAsync("user", TestTenants.Globex, "admin");
        var role = await admin.CreateAsync("Everyone", IdentityApp.ReadAccounts);

        var count = await admin.PreviewDefaultAsync(role.Role);
        using var unconfirmed = await admin.PostAsync(role.Role, "default", new { confirmedUsers = count - 1 });
        var before = await admin.RolesOfAsync(user.Id);
        using var confirmed = await admin.PostAsync(role.Role, "default", new { confirmedUsers = count });
        using var joined = await app.SignInAsync("joins later");

        Assert.Equal(2, count);
        await unconfirmed.AssertProblemAsync(HttpStatusCode.Conflict, "identity.default-role-users-changed");
        Assert.Equal(["teller"], before);
        await confirmed.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(["Everyone", "teller"], (await admin.RolesOfAsync(user.Id)).Order());
        Assert.Equal(["Everyone"], await admin.RolesOfAsync(joined.Id));
        Assert.Equal(["admin"], await other.RolesOfAsync(other.Id));
    }

    [Fact]
    public async Task Making_it_not_default_takes_it_from_nobody_and_gives_it_to_no_new_user()
    {
        await using var app = await RolesApp.StartAsync(_database.Database.ConnectionString);
        using var admin = await app.SignInAsync("admin", roles: "admin");
        using var user = await app.SignInAsync("user");
        using var made = await admin.PostAsync("auditor", "default", new { confirmedUsers = 2 });

        using var undone = await admin.MakeNotDefaultAsync("auditor");
        using var joined = await app.SignInAsync("joins later");

        await undone.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(["auditor"], await admin.RolesOfAsync(user.Id));
        Assert.Empty(await admin.RolesOfAsync(joined.Id));
    }
}
