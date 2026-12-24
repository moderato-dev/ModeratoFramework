using System.Net;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity.Tests;

/// <summary>
/// An OpenID Connect sign-in becomes a login of an app user (ADR-0036): sign-in policy, resolver, role source, role
/// map.
/// </summary>
public sealed class SigningInWithOpenIdConnect
{
    private const string Scheme = BffDefaults.OpenIdConnectScheme;

    [Fact]
    public async Task Under_Open_an_unknown_login_creates_an_app_user_with_the_default_roles()
    {
        await using var app = await IdentityApp.StartAsync(
            settings: With(IdentityApp.OpenSignIn, ($"Moderato:Identity:Schemes:{Scheme}:DefaultRoles:0", "auditor")));
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("s-1", "Jan Janssens"));

        var user = await SigningInAsAPersona.UserAsync(browser);

        var appUser = await app.Users.FindByLoginAsync(
            IdentityApp.OidcLoginProvider(app),
            "s-1",
            TestContext.Current.CancellationToken);
        Assert.NotNull(appUser);
        Assert.Equal("Jan Janssens", appUser.DisplayName);
        Assert.Equal(["auditor"], appUser.Roles);
        Assert.Equal(
            [IdentityApp.ReadAccounts],
            user.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
    }

    [Fact]
    public async Task By_default_a_scheme_is_invite_only_and_an_unknown_login_is_refused_without_creating_an_app_user()
    {
        await using var app = await IdentityApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(browser, new FakeOidcUser("s-2", "Stranger"));

        await callback.AssertProblemAsync(HttpStatusCode.Forbidden, IdentityProblemCodes.SignInRefused);
        Assert.Null(
            await app.Users.FindByLoginAsync(
                IdentityApp.OidcLoginProvider(app),
                "s-2",
                TestContext.Current.CancellationToken));
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
    }

    [Fact]
    public async Task A_known_login_signs_in_as_its_app_user_under_invite_only()
    {
        await using var app = await IdentityApp.StartAsync();
        var known = await AddUserAsync(app, "s-3", roles: ["teller"]);
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("s-3", "Known"));

        var user = await SigningInAsAPersona.UserAsync(browser);

        Assert.Equal(known.Id.ToString(), user.GetProperty("sub").GetString());
        Assert.Equal(
            [IdentityApp.OpenAccounts, IdentityApp.ReadAccounts],
            user.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
    }

    [Fact]
    public async Task A_disabled_app_user_is_refused()
    {
        await using var app = await IdentityApp.StartAsync(settings: IdentityApp.OpenSignIn);
        await AddUserAsync(app, "s-4", isEnabled: false);
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(browser, new FakeOidcUser("s-4", "Disabled"));

        await callback.AssertProblemAsync(HttpStatusCode.Forbidden, IdentityProblemCodes.SignInRefused);
    }

    [Fact]
    public async Task A_sign_in_for_an_unknown_tenant_is_refused_without_creating_an_app_user()
    {
        await using var app = await IdentityApp.StartAsync(settings: IdentityApp.OpenSignIn);
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(
            browser,
            new FakeOidcUser("s-11", "Lost") { Tenant = "gone", TenantId = Guid.CreateVersion7() });

        await callback.AssertProblemAsync(HttpStatusCode.Forbidden, IdentityProblemCodes.SignInRefused);
        Assert.Null(
            await app.Users.FindByLoginAsync(
                IdentityApp.OidcLoginProvider(app),
                "s-11",
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_Entra_ID_login_is_keyed_on_the_object_id_not_the_pairwise_subject()
    {
        await using var app = await IdentityApp.StartAsync(settings: IdentityApp.OpenSignIn);
        using var browser = await app.SignedInBrowserAsync(
            new FakeOidcUser("pairwise-sub", "Entra User") { Claims = new JsonObject { ["oid"] = "object-id-1" } });

        Assert.NotNull(
            await app.Users.FindByLoginAsync(
                IdentityApp.OidcLoginProvider(app),
                "object-id-1",
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_app_user_resolver_links_an_unknown_login_to_an_existing_app_user()
    {
        await using var app = await IdentityApp.StartAsync(i => i.UseAppUserResolver<StudentNumberResolver>());
        var student = await AddUserAsync(app, "other-login", roles: ["auditor"]);
        StudentNumberResolver.Students["S-42"] = student.Id;
        using var browser = await app.SignedInBrowserAsync(
            new FakeOidcUser("s-5", "Student") { Claims = new JsonObject { ["student_number"] = "S-42" } });

        var user = await SigningInAsAPersona.UserAsync(browser);

        Assert.Equal(student.Id.ToString(), user.GetProperty("sub").GetString());
        var logins = await app.Users.GetLoginsAsync(student.Id, TestContext.Current.CancellationToken);
        Assert.Contains(
            logins,
            login => login.ProviderKey == "s-5" && login.LoginProvider == IdentityApp.OidcLoginProvider(app));
    }

    [Fact]
    public async Task A_resolved_app_user_that_is_disabled_is_refused_and_does_not_get_the_login()
    {
        await using var app = await IdentityApp.StartAsync(
            i => i.UseAppUserResolver<StudentNumberResolver>(),
            IdentityApp.OpenSignIn);
        var student = await AddUserAsync(app, "other-login-2", isEnabled: false);
        StudentNumberResolver.Students["S-43"] = student.Id;
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(
            browser,
            new FakeOidcUser("s-9", "Disabled student") { Claims = new JsonObject { ["student_number"] = "S-43" } });

        await callback.AssertProblemAsync(HttpStatusCode.Forbidden, IdentityProblemCodes.SignInRefused);
        Assert.DoesNotContain(
            await app.Users.GetLoginsAsync(student.Id, TestContext.Current.CancellationToken),
            login => login.ProviderKey == "s-9");
        Assert.Null(
            await app.Users.FindByLoginAsync(
                IdentityApp.OidcLoginProvider(app),
                "s-9",
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_identity_provider_cannot_pick_the_scheme_the_claims_role_source_sees_with_a_bff_scheme_claim()
    {
        await using var app = await IdentityApp.StartAsync(settings: With(IdentityApp.OpenSignIn,
            ("Moderato:Identity:RoleSource:Kind", "Claims"),
            ("Moderato:Identity:RoleSource:Schemes:0", "another-scheme"),
            ("Moderato:Identity:RoleMap:bank-teller:0", "teller")));
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("s-10", "Injector")
        {
            Roles = ["bank-teller"],
            Claims = new JsonObject { [BffDefaults.SignInSchemeClaimType] = "another-scheme" },
        });

        var user = await SigningInAsAPersona.UserAsync(browser);

        Assert.Empty(user.GetProperty("permissions").EnumerateArray());
    }

    [Fact]
    public async Task With_the_claims_role_source_mapped_provider_roles_go_onto_the_app_user_unmapped_ones_grant_none()
    {
        await using var app = await IdentityApp.StartAsync(settings: With(IdentityApp.OpenSignIn,
            ("Moderato:Identity:RoleSource:Kind", "Claims"),
            ("Moderato:Identity:RoleSource:Schemes:0", Scheme),
            ("Moderato:Identity:RoleMap:bank-teller:0", "teller")));
        using var browser = await app.SignedInBrowserAsync(
            new FakeOidcUser("s-6", "Teller") { Roles = ["bank-teller", "admin"] });

        var user = await SigningInAsAPersona.UserAsync(browser);

        var appUser = await app.Users.FindByLoginAsync(
            IdentityApp.OidcLoginProvider(app),
            "s-6",
            TestContext.Current.CancellationToken);
        Assert.Equal(["teller"], appUser!.Roles);
        Assert.Equal(
            [IdentityApp.OpenAccounts, IdentityApp.ReadAccounts],
            user.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
    }

    [Fact]
    public async Task Claims_of_a_scheme_the_claims_role_source_does_not_list_are_ignored()
    {
        await using var app = await IdentityApp.StartAsync(settings: With(IdentityApp.OpenSignIn,
            ("Moderato:Identity:RoleSource:Kind", "Claims"),
            ("Moderato:Identity:RoleSource:Schemes:0", "another-scheme"),
            ("Moderato:Identity:RoleMap:bank-teller:0", "teller")));
        using var browser = await app.SignedInBrowserAsync(
            new FakeOidcUser("s-7", "Teller") { Roles = ["bank-teller"] });

        var user = await SigningInAsAPersona.UserAsync(browser);

        Assert.Empty(user.GetProperty("permissions").EnumerateArray());
    }

    [Fact]
    public async Task Roles_given_in_code_map_to_permissions_next_to_the_configuration()
    {
        await using var app = await IdentityApp.StartAsync(i => i.AddRole("opener", IdentityApp.OpenAccounts));
        await AddUserAsync(app, "s-8", roles: ["opener", "auditor"]);
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("s-8", "Opener"));

        var user = await SigningInAsAPersona.UserAsync(browser);

        Assert.Equal(
            [IdentityApp.OpenAccounts, IdentityApp.ReadAccounts],
            user.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
    }

    internal static async Task<AppUser> AddUserAsync(
        IdentityApp app,
        string providerKey,
        IReadOnlyList<string>? roles = null,
        bool isEnabled = true)
    {
        var user = new AppUser(AppUserId.New(app.Time), providerKey) { Roles = roles ?? [], IsEnabled = isEnabled };
        Assert.True(
            await app.Users.CreateAsync(
                user,
                new UserLoginInfo(IdentityApp.OidcLoginProvider(app), providerKey, null),
                TestContext.Current.CancellationToken));
        return user;
    }

    internal static Dictionary<string, string?> With(
        IReadOnlyDictionary<string, string?> settings,
        params (string Key, string Value)[] more)
    {
        var all = new Dictionary<string, string?>(settings);
        foreach (var (key, value) in more)
            all[key] = value;
        return all;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1812",
        Justification = "Created by the DI container.")]
    private sealed class StudentNumberResolver : IAppUserResolver
    {
        public static readonly Dictionary<string, AppUserId> Students = [];

        public ValueTask<AppUserId?> ResolveAsync(UserLoginInfo login, ClaimsPrincipal signIn, CancellationToken ct) =>
            ValueTask.FromResult(
                signIn.FindFirst("student_number")?.Value is { } number && Students.TryGetValue(number, out var id)
                    ? id
                    : (AppUserId?)null);
    }
}
