using System.Net;
using System.Security.Claims;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity.Tests;

/// <summary>Users and roles managed by the identity provider (ADR-0062), chosen in code.</summary>
public sealed class SigningInWithProviderManagedUsers
{
    private static readonly Dictionary<string, string[]> RoleMap = new() { ["bank-teller"] = ["teller"] };

    [Fact]
    public async Task Everyone_the_provider_lets_in_gets_an_app_user_with_the_roles_of_the_claims()
    {
        await using var app = await IdentityApp.StartAsync(identity => identity.UseProviderManagedUsers(RoleMap));

        using var browser = await app.SignedInBrowserAsync(
            new FakeOidcUser("p-1", "Provider") { Roles = ["bank-teller", "unknown"] });

        Assert.Equal([IdentityApp.OpenAccounts, IdentityApp.ReadAccounts], await PermissionsAsync(browser));
    }

    [Fact]
    public async Task Without_a_mapped_claim_the_app_user_has_no_permissions()
    {
        await using var app = await IdentityApp.StartAsync(identity => identity.UseProviderManagedUsers(RoleMap));

        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("p-2", "None") { Roles = ["unknown"] });

        Assert.Empty(await PermissionsAsync(browser));
    }

    [Fact]
    public async Task A_configured_sign_in_policy_of_the_scheme_stays()
    {
        await using var app = await IdentityApp.StartAsync(
            identity => identity.UseProviderManagedUsers(RoleMap),
            new Dictionary<string, string?>
            {
                [$"Moderato:Identity:Schemes:{BffDefaults.OpenIdConnectScheme}:SignIn"] = "InviteOnly",
            });
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(browser, new FakeOidcUser("p-3", "Uninvited"));

        await callback.AssertProblemAsync(HttpStatusCode.Forbidden, IdentityProblemCodes.SignInRefused);
    }

    [Fact]
    public async Task An_own_role_source_replaces_the_claims_without_other_changes()
    {
        await using var app = await IdentityApp.StartAsync(
            identity => identity.UseProviderManagedUsers(RoleMap).UseRoleSource<EveryoneAudits>());

        using var browser = await app.SignedInBrowserAsync(
            new FakeOidcUser("p-4", "Own source") { Roles = ["bank-teller"] });

        Assert.Equal([IdentityApp.ReadAccounts], await PermissionsAsync(browser));
    }

    private static async Task<IReadOnlyList<string?>> PermissionsAsync(Browser browser) =>
        [
            .. (await SigningInAsAPersona.UserAsync(browser)).GetProperty("permissions").EnumerateArray().Select(
                permission => permission.GetString())
        ];

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1812",
        Justification = "Created by dependency injection.")]
    private sealed class EveryoneAudits : IRoleSource
    {
        public ValueTask<IReadOnlyList<string>> GetRolesAsync(
            AppUserId user,
            string scheme,
            ClaimsPrincipal? signIn,
            CancellationToken ct) => ValueTask.FromResult<IReadOnlyList<string>>(["auditor"]);
    }
}
