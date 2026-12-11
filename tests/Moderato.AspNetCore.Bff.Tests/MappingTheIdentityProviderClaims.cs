using System.Net;
using System.Text.Json;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>From the ID token to the Moderato claims: <c>sub</c>, <c>name</c>, <c>email</c>, <c>tenant_id</c>, <c>permission</c>.</summary>
public sealed class MappingTheIdentityProviderClaims
{
    [Fact]
    public async Task Roles_become_the_permissions_configured_for_them_and_nothing_else()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(new FakeUser("u-1", "Jan", TenantId: "acme", RealmRoles: ["auditor", "teller", "offline_access"]));

        Assert.Equal([BffApp.OpenAccounts, BffApp.ReadAccounts], await PermissionsAsync(browser));
    }

    [Fact]
    public async Task A_user_without_a_mapped_role_has_no_permissions()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(new FakeUser("u-1", "Jan", TenantId: "acme", RealmRoles: ["default-roles-test"]));

        Assert.Empty(await PermissionsAsync(browser));
    }

    [Fact]
    public async Task Roles_can_come_from_a_top_level_claim_as_Entra_ID_app_roles_do()
    {
        await using var app = await BffApp.StartAsync(new Dictionary<string, string?> { ["Moderato:Bff:RoleClaimType"] = "roles" });
        using var browser = await app.SignedInBrowserAsync(new FakeUser("u-1", "Jan", TenantId: "acme", RealmRoles: ["teller"]) { Roles = ["auditor"] });

        Assert.Equal([BffApp.ReadAccounts], await PermissionsAsync(browser));
    }

    [Fact]
    public async Task The_tenant_claim_reaches_the_tenant_context_and_the_subject_the_current_user()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(new FakeUser("u-7", "Jan", TenantId: "globex", RealmRoles: ["auditor"]));

        using var response = await browser.FetchAsync("/accounts");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var accounts = await response.Content.ReadFromJsonAsync<BffApp.AccountsResponse>(TestContext.Current.CancellationToken);
        Assert.Equal(new BffApp.AccountsResponse("globex", "u-7"), accounts);
    }

    [Fact]
    public async Task The_identity_provider_claim_that_names_the_tenant_is_configurable()
    {
        await using var app = await BffApp.StartAsync(configure: options => options.TenantClaimType = "preferred_username");
        using var browser = await app.SignedInBrowserAsync(new FakeUser("acme", "Jan", TenantId: "globex", RealmRoles: ["auditor"]));

        using var response = await browser.FetchAsync("/accounts");

        var accounts = await response.Content.ReadFromJsonAsync<BffApp.AccountsResponse>(TestContext.Current.CancellationToken);
        Assert.Equal("acme", accounts!.TenantId);
    }

    private static async Task<IEnumerable<string?>> PermissionsAsync(Browser browser)
    {
        using var response = await browser.FetchAsync("/bff/user");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return [.. json.RootElement.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString())];
    }
}
