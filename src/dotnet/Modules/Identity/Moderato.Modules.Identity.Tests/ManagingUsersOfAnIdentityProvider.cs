using System.Net;
using Microsoft.AspNetCore.Builder;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ManagingUsersOfAnIdentityProvider(
    IdentityDatabase database
) : IClassFixture<IdentityDatabase>
{
    private const string Users = "/api/moderato/identity/users";

    private static readonly Dictionary<string, string[]> RoleMap = new()
    {
        ["app-admin"] = ["admin"],
        ["app-teller"] = ["teller"],
    };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Their_roles_are_read_only_with_the_time_of_the_last_sign_in_and_sync()
    {
        await using var app = await StartAsync();
        using var admin = await SignInAsync(app, "sync-admin", "app-admin");
        using var teller = await SignInAsync(app, "sync-teller", "app-teller");
        var signedInAt = app.Time.GetUtcNow();

        var read = await PermissionsAsync(admin, await IdAsync(teller));

        Assert.True(read.HasExternalRoles);
        Assert.Equal((signedInAt, signedInAt), (read.LastSignInAt, read.RolesSyncedAt));
        var role = Assert.Single(read.Roles);
        Assert.Equal(("teller", true, false), (role.Name, role.IsExternal, role.CanRemove));
        Assert.Empty(read.AssignableRoles);
        Assert.All(read.Permissions, permission => Assert.True(Assert.Single(permission.Sources).IsExternal));
        Assert.Contains(read.Permissions, permission => permission.Permission == IdentityApp.OpenAccounts);
    }

    [Fact]
    public async Task A_next_sign_in_with_the_same_roles_is_a_sync_too()
    {
        await using var app = await StartAsync();
        using var admin = await SignInAsync(app, "again-admin", "app-admin");
        using var first = await SignInAsync(app, "again-teller", "app-teller");
        app.Time.Advance(TimeSpan.FromMinutes(5));
        using var second = await SignInAsync(app, "again-teller", "app-teller");

        var read = await PermissionsAsync(admin, await IdAsync(second));

        Assert.Equal(app.Time.GetUtcNow(), read.RolesSyncedAt);
    }

    [Fact]
    public async Task They_are_blocked_in_the_app_and_there_is_nothing_to_give_or_take_away()
    {
        await using var app = await StartAsync();
        using var admin = await SignInAsync(app, "block-admin", "app-admin");
        using var teller = await SignInAsync(app, "block-teller", "app-teller");
        var id = await IdAsync(teller);

        using var assigned = await admin.SendJsonAsync(HttpMethod.Put, $"{Users}/{id}/roles/admin");
        using var blocked = await admin.SendJsonAsync(HttpMethod.Post, $"{Users}/{id}/disable");
        using var after = await teller.FetchAsync("/me");
        using var refused = await teller.SendJsonAsync(HttpMethod.Get, $"{Users}/{id}");

        await assigned.AssertStatusAsync(HttpStatusCode.NotFound);
        await blocked.AssertStatusAsync(HttpStatusCode.NoContent);
        await after.AssertStatusAsync(HttpStatusCode.Unauthorized);
        await refused.AssertStatusAsync(HttpStatusCode.Unauthorized);
    }

    private static Task<Browser> SignInAsync(IdentityApp app, string subject, params string[] roles) =>
        app.SignedInBrowserAsync(new FakeOidcUser(subject, subject) { Roles = roles });

    private static async Task<Guid> IdAsync(Browser browser)
    {
        using var response = await browser.FetchAsync("/me");
        return Guid.Parse((await response.Content.ReadFromJsonAsync<IdentityApp.MeResponse>(Cancel))!.UserId!);
    }

    private static async Task<UserPermissionsResponse> PermissionsAsync(Browser admin, Guid user)
    {
        using var response = await admin.SendJsonAsync(HttpMethod.Get, $"{Users}/{user}/permissions");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<UserPermissionsResponse>(Cancel))!;
    }

    private Task<IdentityApp> StartAsync() => IdentityApp.StartAsync(
        identity => identity
            .UseProviderManagedUsers(RoleMap)
            .AddRole("admin", [.. IdentityPermissions.All, IdentityApp.ReadAccounts, IdentityApp.OpenAccounts]),
        store: builder =>
        {
            builder.AddMessagingWithoutRelay();
            builder.Services.AddModeratoETags();
            builder.AddIdentityModule(
                identity => identity.UseSqlServer(database.Database.ConnectionString).ManageUsers());
        },
        map: web => web.MapGroup("").RequireBffCsrfHeader().MapModules(),
        isMultiTenant: false);
}
