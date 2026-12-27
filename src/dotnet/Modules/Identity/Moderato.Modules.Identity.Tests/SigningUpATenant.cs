using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants;
using Moderato.Modules.Tenants.Contracts;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Identity.Tests;

// The app lets nobody in by itself (InviteOnly): only the first admin gets into a new tenant.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class SigningUpATenant(
    SignUpDatabase database
) : IClassFixture<SignUpDatabase>
{
    private const string Ada = "ada@acme.test";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_tenant_its_first_user_and_the_admin_role_are_created_in_one_go()
    {
        await using var app = await StartAsync();

        var tenant = (await SignUpAsync(app, "whole", AddAdaAsync)).Value.TenantId;

        await using var scope = InTenant(app, tenant);
        var ada = (await scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>().FindByNameAsync(
            Ada))!;
        var user = await scope.ServiceProvider.GetRequiredService<IAppUserStore>().FindByIdAsync(
            AppUserId.From(ada.Id),
            Cancel);
        Assert.Equal(["admin"], user!.Roles);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task When_the_apps_own_part_fails_nothing_is_left_behind(bool isThrowing)
    {
        await using var app = await StartAsync();
        var slug = isThrowing ? "thrown" : "failed";
        var users = await CountAsync("[identity].AspNetUsers");
        var messages = await CountAsync("[identity].OutboxMessages");
        async Task<Result<InvalidAdminEmailError>> FailAsync(IServiceProvider services, CancellationToken token)
        {
            Assert.True((await AddAdaAsync(services, token)).IsSuccess);
            return isThrowing
                ? throw new InvalidOperationException("The app's own data.")
                : new InvalidAdminEmailError();
        }

        if (isThrowing)
            await Assert.ThrowsAsync<InvalidOperationException>(() => SignUpAsync(app, slug, FailAsync));
        else
            Assert.True((await SignUpAsync(app, slug, FailAsync)).IsFailure);

        Assert.Equal(users, await CountAsync("[identity].AspNetUsers"));
        Assert.Equal(messages, await CountAsync("[identity].OutboxMessages"));
        Assert.Equal(0, await CountAsync($"[tenants].Tenants WHERE Slug = '{slug}'"));
        Assert.True((await SignUpAsync(app, slug, AddAdaAsync)).IsSuccess);
    }

    [Fact]
    public async Task The_named_address_becomes_admin_at_its_first_verified_sign_in()
    {
        await using var app = await StartAsync();
        var tenant = await CreateWithNamedAdminAsync(app, "named", "Ada@Acme.test");
        var other = await CreateWithNamedAdminAsync(app, "named-other", "bob@acme.test");

        Assert.Null(await SignInAsync(app, tenant, "mallory", "mallory@acme.test"));
        Assert.Null(await SignInAsync(app, tenant, "mallory", Ada, isVerified: false));
        Assert.Null(await SignInAsync(app, other, "ada", Ada));
        Assert.Equal(["admin"], await SignInAsync(app, tenant, "ada", Ada));
        Assert.Equal(["admin"], await SignInAsync(app, tenant, "ada", Ada));
        Assert.Null(await SignInAsync(app, tenant, "someone-else", Ada));
        Assert.Equal(0, await CountAsync($"[identity].NamedTenantAdmins WHERE TenantId = '{tenant}'"));
    }

    [Fact]
    public async Task An_address_that_Entra_ID_verified_counts_too()
    {
        await using var app = await StartAsync();
        var tenant = await CreateWithNamedAdminAsync(app, "entra", Ada);
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(
            browser,
            new FakeOidcUser("ada", "ada")
            {
                Email = Ada,
                IsEmailVerified = false,
                Claims = new JsonObject { ["xms_edov"] = "1" },
            },
            tenant.ToString());

        Assert.Equal("/", callback.Headers.Location?.ToString());
    }

    [Fact]
    public async Task An_identity_provider_that_knows_no_tenants_lets_in_only_the_named_admin_and_the_members()
    {
        await using var app = await StartAsync();
        var tenant = await CreateWithNamedAdminAsync(app, "no-claim", Ada);
        var other = await CreateWithNamedAdminAsync(app, "no-claim-other", "bob@acme.test");

        Assert.Equal(BffDefaults.TenantNoAccessPath, await SignInWithoutTenantAsync(app, tenant, "mallory", null));
        Assert.Equal(BffDefaults.TenantNoAccessPath, await SignInWithoutTenantAsync(app, other, "ada", Ada));
        Assert.Equal("/", await SignInWithoutTenantAsync(app, tenant, "ada", Ada));
        Assert.Equal("/", await SignInWithoutTenantAsync(app, tenant, "ada", null));
        Assert.Equal(BffDefaults.TenantNoAccessPath, await SignInWithoutTenantAsync(app, other, "ada", null));
    }

    [Fact]
    public async Task A_member_whose_identity_provider_names_another_tenant_stays_out()
    {
        await using var app = await StartAsync();
        var tenant = await CreateWithNamedAdminAsync(app, "claim", Ada);
        var other = await CreateWithNamedAdminAsync(app, "claim-other", "bob@acme.test");
        Assert.Equal("/", await SignInWithoutTenantAsync(app, tenant, "ada", Ada));

        using var browser = app.CreateBrowser();
        using var callback = await app.SignInAsync(
            browser,
            new FakeOidcUser("ada", "ada") { TenantId = other.Value },
            tenant.ToString());

        Assert.Equal(BffDefaults.TenantNoAccessPath, callback.Headers.Location?.ToString());
    }

    [Fact]
    public async Task A_name_no_longer_works_once_the_tenant_has_an_admin()
    {
        await using var app = await StartAsync();
        var tenant = (await SignUpAsync(app, "has-admin", AddAdaAsync)).Value.TenantId;
        await using var scope = InTenant(app, tenant);
        var admins = scope.ServiceProvider.GetRequiredService<ITenantAdmins>();

        Assert.True((await admins.NameFirstAsync("bob@acme.test", Cancel)).IsSuccess);

        Assert.Null(await SignInAsync(app, tenant, "bob", "bob@acme.test"));
    }

    [Fact]
    public async Task An_address_that_is_none_is_refused_and_creates_no_tenant()
    {
        await using var app = await StartAsync();

        var created = await SignUpAsync(
            app,
            "no-address",
            (services, token) => services.GetRequiredService<ITenantAdmins>().NameFirstAsync("ada", token));

        Assert.True(created.IsFailure);
        Assert.Equal(0, await CountAsync("[tenants].Tenants WHERE Slug = 'no-address'"));
    }

    private static async Task<Result<InvalidAdminEmailError>> AddAdaAsync(
        IServiceProvider services,
        CancellationToken token)
    {
        var user = new IdentityModuleUser(Ada);
        var users = services.GetRequiredService<UserManager<IdentityModuleUser>>();
        Assert.True((await users.CreateAsync(user, "Correct-horse-9")).Succeeded);
        Assert.True((await services.GetRequiredService<ITenantAdmins>().AddAsync(user.Id, token)).IsSuccess);
        return new Success();
    }

    private static async Task<Result<TenantResponse, InvalidAdminEmailError>> SignUpAsync(
        IdentityApp app,
        string slug,
        Func<IServiceProvider, CancellationToken, Task<Result<InvalidAdminEmailError>>> setUp)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ITenantCreator>().CreateAsync(
            new NewTenant(TenantSlug.From(slug), slug),
            error => throw new InvalidOperationException(error.ToString()),
            setUp,
            Cancel);
    }

    private static async Task<TenantId> CreateWithNamedAdminAsync(IdentityApp app, string slug, string email)
    {
        var login = new UserLoginInfo(IdentityApp.OidcLoginProvider(app), slug, null);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<IAppUserStore>().CreateAsync(
                new AppUser(AppUserId.New(app.Time), "Platform admin") { Roles = ["platform"] },
                login,
                Cancel));
        }

        using var platform = await app.SignedInBrowserAsync(new FakeOidcUser(slug, "Platform admin"));
        using var response = await platform.SendJsonAsync(
            HttpMethod.Post,
            "/api/moderato/tenants",
            new { slug, name = slug, firstAdminEmail = email });
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<TenantResponse>(Cancel))!.TenantId;
    }

    // Where the sign-in ends.
    private static async Task<string?> SignInWithoutTenantAsync(
        IdentityApp app,
        TenantId tenant,
        string subject,
        string? email)
    {
        using var browser = app.CreateBrowser();
        using var callback = await app.SignInAsync(
            browser,
            new FakeOidcUser(subject, subject) { Email = email },
            tenant.ToString());
        return callback.Headers.Location?.ToString();
    }

    // The roles in the tenant, or null when the sign-in is refused.
    private static async Task<IReadOnlyList<string>?> SignInAsync(
        IdentityApp app,
        TenantId tenant,
        string subject,
        string email,
        bool isVerified = true)
    {
        using var browser = app.CreateBrowser();
        using var callback = await app.SignInAsync(browser, new FakeOidcUser(subject, subject)
        {
            TenantId = tenant.Value,
            Email = email,
            IsEmailVerified = isVerified,
        });
        // Or with the reason: a user of the tenant has the address.
        var page = callback.Headers.Location!.OriginalString;
        if (page.StartsWith(BffDefaults.SignInRefusedPath, StringComparison.Ordinal))
            return null;

        using var response = await browser.FetchAsync("/me");
        var me = (await response.Content.ReadFromJsonAsync<IdentityApp.MeResponse>(Cancel))!;
        await using var scope = InTenant(app, tenant);
        return (await scope.ServiceProvider.GetRequiredService<IAppUserStore>().FindByIdAsync(
            AppUserId.Parse(me.UserId!, null),
            Cancel))!.Roles;
    }

    private Task<IdentityApp> StartAsync() => IdentityApp.StartAsync(
        identity => identity
            .AddRole("admin", RoleLevels.Tenant, IdentityPermissions.All)
            .AddRole("platform", RoleLevels.App, TenantsPermissions.All)
            .AddRole("teller", RoleLevels.Tenant)
            .AddRole("auditor", RoleLevels.Tenant),
        store: builder =>
        {
            builder.AddMessagingWithoutRelay();
            builder.Services.AddModeratoETags();
            builder.AddTenantsModule(tenants => tenants
                .UseSqlServer(database.Database.ConnectionString)
                .CreatedByPlatformAdmins()
                .ReserveOldSlugs());
            builder.AddIdentityModule(identity => identity
                .UseSqlServer(database.Database.ConnectionString)
                .UseUsersPerTenant()
                .ManageRoles(roles => roles.UseTenantAdminRole("admin")));
        },
        map: web => web.MapGroup("").RequireBffCsrfHeader().MapModules());

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security",
        "CA2100",
        Justification = "The test's own literals.")]
    private async Task<int> CountAsync(string from)
    {
        await using var connection = new SqlConnection(database.Database.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new SqlCommand($"SELECT COUNT(*) FROM {from}", connection);
        return (int)(await command.ExecuteScalarAsync(Cancel))!;
    }

    private static AsyncServiceScope InTenant(IdentityApp app, TenantId tenant)
    {
        var scope = app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenant);
        return scope;
    }
}
