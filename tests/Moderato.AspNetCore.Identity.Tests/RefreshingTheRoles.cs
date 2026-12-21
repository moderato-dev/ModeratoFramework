using System.Net;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity.Tests;

/// <summary>
/// Role refresh through cookie re-validation (ADR-0036, <c>RoleRefresh</c>): database and own sources, not only at
/// sign-in.
/// </summary>
public sealed class RefreshingTheRoles
{
    [Fact]
    public async Task Changed_roles_reach_the_session_once_the_refresh_interval_has_passed()
    {
        await using var app = await IdentityApp.StartAsync();
        var appUser = await SigningInWithOpenIdConnect.AddUserAsync(app, "r-1", roles: ["auditor"]);
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("r-1", "Refreshed"));
        await app.Users.UpdateAsync(appUser with { Roles = ["teller"] }, TestContext.Current.CancellationToken);

        app.Time.Advance(TimeSpan.FromMinutes(14));
        var before = await PermissionsAsync(browser);
        app.Time.Advance(TimeSpan.FromMinutes(2));
        var after = await PermissionsAsync(browser);

        Assert.Equal([IdentityApp.ReadAccounts], before);
        Assert.Equal([IdentityApp.OpenAccounts, IdentityApp.ReadAccounts], after);
    }

    [Fact]
    public async Task With_every_request_changed_roles_reach_the_next_request()
    {
        await using var app = await IdentityApp.StartAsync(
            settings: new Dictionary<string, string?> { ["Moderato:Identity:RoleRefresh"] = "EveryRequest" });
        var appUser = await SigningInWithOpenIdConnect.AddUserAsync(app, "r-2", roles: ["teller"]);
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("r-2", "Refreshed"));

        await app.Users.UpdateAsync(appUser with { Roles = [] }, TestContext.Current.CancellationToken);
        using var response = await browser.FetchAsync("/accounts", HttpMethod.Post);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task With_every_request_an_unchanged_session_is_not_issued_again()
    {
        await using var app = await IdentityApp.StartAsync(
            settings: new Dictionary<string, string?> { ["Moderato:Identity:RoleRefresh"] = "EveryRequest" });
        await SigningInWithOpenIdConnect.AddUserAsync(app, "r-4", roles: ["teller"]);
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("r-4", "Unchanged"));

        using var response = await browser.FetchAsync(BffDefaults.UserPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task A_disabled_app_user_loses_the_session_at_the_next_refresh()
    {
        await using var app = await IdentityApp.StartAsync(
            settings: new Dictionary<string, string?> { ["Moderato:Identity:RoleRefresh"] = "EveryRequest" });
        var appUser = await SigningInWithOpenIdConnect.AddUserAsync(app, "r-3", roles: ["teller"]);
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("r-3", "Disabled later"));

        await app.Users.UpdateAsync(appUser with { IsEnabled = false }, TestContext.Current.CancellationToken);
        using var response = await browser.FetchAsync(BffDefaults.UserPath);

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized);
    }

    private static async Task<IReadOnlyList<string?>> PermissionsAsync(Browser browser) =>
        [
            .. (await SigningInAsAPersona.UserAsync(browser)).GetProperty("permissions").EnumerateArray().Select(
                permission => permission.GetString())
        ];
}
