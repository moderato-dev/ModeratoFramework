using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class SigningInWithUsersPerTenant(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    [Fact]
    public async Task The_same_login_in_two_tenants_gives_two_app_users_and_each_is_found_again()
    {
        await using var app = await StartAsync();

        var acme = await SignInAsync(app, "both", TestTenants.Acme);
        var globex = await SignInAsync(app, "both", TestTenants.Globex);

        Assert.NotEqual(acme, globex);
        Assert.Equal(acme, await SignInAsync(app, "both", TestTenants.Acme));
        Assert.Equal(globex, await SignInAsync(app, "both", TestTenants.Globex));
    }

    [Fact]
    public async Task Two_first_sign_ins_at_the_same_moment_create_one_app_user_in_the_tenant()
    {
        await using var app = await StartAsync();

        var ids = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => SignInAsync(app, "twice", TestTenants.Acme)));

        Assert.Single(ids.Distinct());
    }

    [Fact]
    public async Task A_sign_in_without_a_tenant_is_a_user_of_the_platform_in_no_tenant()
    {
        await using var app = await StartAsync();

        var platform = await SignInAsync(app, "operator", tenant: null);

        Assert.NotEqual(platform, await SignInAsync(app, "operator", TestTenants.Acme));
        Assert.Equal(platform, await SignInAsync(app, "operator", tenant: null));
    }

    [Fact]
    public async Task The_events_carry_the_tenant_next_to_the_app_user()
    {
        await using var app = await StartAsync();

        var id = await SignInAsync(app, "event", TestTenants.Acme);

        var created = Assert.Single(
            await database.Database.ReadOutboxAsync("identity", "identity.app-user-created.v1", Cancel),
            message => message.Body.GetProperty("appUserId").GetString() == id);
        Assert.Equal(TestTenants.Acme, created.Headers["tenant-id"]);
    }

    [Fact]
    public async Task The_session_of_a_tenant_user_survives_the_role_refresh()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignedInBrowserAsync(User("refresh", TestTenants.Acme));

        app.Time.Advance(TimeSpan.FromMinutes(20));

        using var me = await browser.FetchAsync("/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task A_user_of_another_tenant_is_not_found()
    {
        await using var app = await StartAsync();
        var acme = AppUserId.Parse((await SignInAsync(app, "hidden", TestTenants.Acme))!, null);

        Assert.NotNull(await FindAsync(app, acme, TestTenants.Acme));
        Assert.Null(await FindAsync(app, acme, TestTenants.Globex));
        Assert.Null(await FindAsync(app, acme, tenant: null));
    }

    [Fact]
    public async Task Two_tenants_can_use_the_same_user_name_one_tenant_cannot_use_it_twice()
    {
        await using var app = await StartAsync();

        Assert.True(await CreateAccountAsync(app, "same@contoso.test", TestTenants.Acme));
        Assert.True(await CreateAccountAsync(app, "same@contoso.test", TestTenants.Globex));
        Assert.False(await CreateAccountAsync(app, "same@contoso.test", TestTenants.Acme));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private Task<IdentityApp> StartAsync() => IdentityApp.StartAsync(
        settings: IdentityApp.OpenSignIn,
        store: builder =>
        {
            builder.AddMessagingWithoutRelay();
            builder.AddIdentityModule(
                identity => identity.UseSqlServer(database.Database.ConnectionString).UseUsersPerTenant());
        });

    private static FakeOidcUser User(string subject, string? tenant) => tenant is null
        ? new FakeOidcUser(subject, subject)
        : new FakeOidcUser(subject, subject) { Tenant = "a-tenant", TenantId = Guid.Parse(tenant) };

    private static async Task<string?> SignInAsync(IdentityApp app, string subject, string? tenant)
    {
        using var browser = await app.SignedInBrowserAsync(User(subject, tenant));
        using var response = await browser.FetchAsync("/bff/user");
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("sub").GetString();
    }

    private static async Task<AppUser?> FindAsync(IdentityApp app, AppUserId id, string? tenant)
    {
        await using var scope = InTenant(app, tenant);
        return await scope.ServiceProvider.GetRequiredService<IAppUserStore>().FindByIdAsync(id, Cancel);
    }

    private static async Task<bool> CreateAccountAsync(IdentityApp app, string userName, string tenant)
    {
        await using var scope = InTenant(app, tenant);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        return (await users.CreateAsync(new IdentityModuleUser(userName))).Succeeded;
    }

    private static AsyncServiceScope InTenant(IdentityApp app, string? tenant)
    {
        var scope = app.Services.CreateAsyncScope();
        if (tenant is not null)
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenant, null));
        return scope;
    }
}
