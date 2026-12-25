using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants;
using Moderato.Modules.Tenants.Contracts;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ManagingUsersFromThePlatform(
    SignUpDatabase database
) : IClassFixture<SignUpDatabase>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_platform_admin_sees_the_users_of_one_tenant_and_not_its_data()
    {
        await using var app = await StartAsync();
        using var platform = await PlatformAdminAsync(app, "sees");
        var tenant = await CreateTenantAsync(platform, "sees");
        var other = await CreateTenantAsync(platform, "sees-other");
        using var member = await MemberAsync(app, tenant, "ada");
        using var stranger = await MemberAsync(app, other, "bob");

        var users = await UsersAsync(platform, tenant);
        using var data = await platform.SendJsonAsync(HttpMethod.Post, "/accounts");
        using var fromTenant = await SearchAsync(member, tenant);

        Assert.Equal(["ada"], users.Items.Select(user => user.DisplayName));
        await data.AssertProblemAsync(HttpStatusCode.Forbidden, "tenancy.tenant-required");
        await fromTenant.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_blocked_user_is_out_at_once_until_enabled_again()
    {
        await using var app = await StartAsync();
        using var platform = await PlatformAdminAsync(app, "blocks");
        var tenant = await CreateTenantAsync(platform, "blocks");
        using var member = await MemberAsync(app, tenant, "carol");
        var user = Assert.Single((await UsersAsync(platform, tenant)).Items);

        using var disabled = await SwitchAsync(platform, tenant, user.AppUserId, "disable");
        using var during = await member.FetchAsync("/me");
        using var enabled = await SwitchAsync(platform, tenant, user.AppUserId, "enable");
        using var back = await MemberAsync(app, tenant, "carol");
        using var after = await back.FetchAsync("/me");

        await disabled.AssertStatusAsync(HttpStatusCode.NoContent);
        await during.AssertStatusAsync(HttpStatusCode.Unauthorized);
        await enabled.AssertStatusAsync(HttpStatusCode.NoContent);
        await after.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_users_of_a_suspended_tenant_are_managed_too()
    {
        await using var app = await StartAsync();
        using var platform = await PlatformAdminAsync(app, "suspended");
        var tenant = await CreateTenantAsync(platform, "suspended");
        using var member = await MemberAsync(app, tenant, "dave");
        using var suspended = await platform.SendJsonAsync(
            HttpMethod.Post,
            $"/api/moderato/tenants/{tenant}/suspend");

        var user = Assert.Single((await UsersAsync(platform, tenant)).Items);
        using var disabled = await SwitchAsync(platform, tenant, user.AppUserId, "disable");

        await suspended.AssertStatusAsync(HttpStatusCode.OK);
        await disabled.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.False(Assert.Single((await UsersAsync(platform, tenant)).Items).IsEnabled);
    }

    [Fact]
    public async Task The_last_tenant_admin_and_a_user_of_another_tenant_are_refused()
    {
        await using var app = await StartAsync();
        using var platform = await PlatformAdminAsync(app, "refused");
        var tenant = await CreateTenantAsync(platform, "refused", "erin@acme.test");
        var other = await CreateTenantAsync(platform, "refused-other");
        using var admin = await MemberAsync(app, tenant, "erin", "erin@acme.test");
        var user = Assert.Single((await UsersAsync(platform, tenant)).Items);

        using var last = await SwitchAsync(platform, tenant, user.AppUserId, "disable");
        using var elsewhere = await SwitchAsync(platform, other, user.AppUserId, "disable");

        await last.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.last-tenant-admin");
        await elsewhere.AssertProblemAsync(HttpStatusCode.NotFound, "identity.user-not-found");
    }

    [Fact]
    public async Task A_role_of_a_tenant_grants_nothing_to_a_user_without_one()
    {
        await using var app = await StartAsync();
        using var visitor = await PlatformAdminAsync(app, "visitor", role: "admin");

        using var response = await visitor.FetchAsync("/bff/user");

        var user = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Empty(user.GetProperty("permissions").EnumerateArray());
    }

    // As an app with local accounts (dotnet new moderato-app --auth local).
    [Fact]
    public async Task The_users_of_a_tenant_are_managed_too_when_the_app_does_not_manage_roles()
    {
        await using var app = await StartAsync(hasManagedRoles: false);
        using var platform = await PlatformAdminAsync(app, "no-roles");
        var tenant = await CreateTenantAsync(platform, "no-roles");
        using var member = await MemberAsync(app, tenant, "frank");

        var user = Assert.Single((await UsersAsync(platform, tenant)).Items);
        using var disabled = await SwitchAsync(platform, tenant, user.AppUserId, "disable");

        Assert.Equal("frank", user.DisplayName);
        await disabled.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.False(Assert.Single((await UsersAsync(platform, tenant)).Items).IsEnabled);
    }

    private static async Task<Browser> PlatformAdminAsync(IdentityApp app, string subject, string role = "platform")
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<IAppUserStore>().CreateAsync(
                new AppUser(AppUserId.New(app.Time), "Platform admin") { Roles = [role] },
                new UserLoginInfo(IdentityApp.OidcLoginProvider(app), subject, null),
                Cancel));
        }

        return await app.SignedInBrowserAsync(new FakeOidcUser(subject, "Platform admin"));
    }

    private static Task<Browser> MemberAsync(IdentityApp app, Guid tenant, string name, string? email = null) =>
        app.SignedInBrowserAsync(new FakeOidcUser(name, name)
        {
            TenantId = tenant,
            Email = email,
            IsEmailVerified = email is not null,
        });

    private static async Task<Guid> CreateTenantAsync(Browser platform, string slug, string? firstAdminEmail = null)
    {
        using var response = await platform.SendJsonAsync(
            HttpMethod.Post,
            "/api/moderato/tenants",
            new { slug, name = slug, firstAdminEmail });
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<TenantResponse>(Cancel))!.TenantId.Value;
    }

    private static async Task<PagedResult<UserListItem>> UsersAsync(Browser browser, Guid tenant)
    {
        using var response = await SearchAsync(browser, tenant);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PagedResult<UserListItem>>(Cancel))!;
    }

    private static Task<HttpResponseMessage> SearchAsync(Browser browser, Guid tenant) =>
        browser.SendJsonAsync(new HttpMethod("QUERY"), $"/api/moderato/tenants/{tenant}/users", new { });

    private static Task<HttpResponseMessage> SwitchAsync(Browser browser, Guid tenant, Guid user, string action) =>
        browser.SendJsonAsync(HttpMethod.Post, $"/api/moderato/tenants/{tenant}/users/{user}/{action}");

    private Task<IdentityApp> StartAsync(bool hasManagedRoles = true) => IdentityApp.StartAsync(
        identity => identity
            .AddRole("admin", RoleLevels.Tenant, IdentityPermissions.All)
            .AddRole("platform", RoleLevels.App, TenantsPermissions.All)
            .AddRole("teller", RoleLevels.Tenant)
            .AddRole("auditor", RoleLevels.Tenant),
        IdentityApp.OpenSignIn,
        store: builder =>
        {
            builder.AddMessagingWithoutRelay();
            builder.Services.AddModeratoETags();
            builder.AddTenantsModule(tenants => tenants
                .UseSqlServer(database.Database.ConnectionString)
                .CreatedByPlatformAdmins()
                .ReserveOldSlugs());
            builder.AddIdentityModule(identity =>
            {
                identity.UseSqlServer(database.Database.ConnectionString).UseUsersPerTenant();
                if (hasManagedRoles)
                    identity.ManageRoles(roles => roles.UseTenantAdminRole("admin"));
            });
        },
        map: web => web.MapGroup("").RequireBffCsrfHeader().MapModules());
}
