using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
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

    [Theory]
    [InlineData("Database")]
    [InlineData("Claims")]
    public async Task Stored_roles_an_admin_changes_during_a_refresh_are_not_written_back(string roleSource)
    {
        var users = new UsersAnAdminChanges();
        await using var app = await IdentityApp.StartAsync(
            settings: new Dictionary<string, string?>
            {
                ["Moderato:Identity:RoleRefresh"] = "EveryRequest",
                ["Moderato:Identity:RoleSource:Kind"] = roleSource,
                ["Moderato:Identity:RoleSource:Schemes:0"] = "another-scheme",
            },
            store: builder => builder.Services.AddSingleton<IAppUserStore>(users));
        await SigningInWithOpenIdConnect.AddUserAsync(app, "r-5", roles: ["auditor", "teller"]);
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("r-5", "Changed meanwhile"));

        users.IsTakingARoleAwayAfterEachRead = true;
        using var response = await browser.FetchAsync(BffDefaults.UserPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(users.RolesTakenAway > 0);
        Assert.Equal(0, users.RolesWritten);
    }

    private static async Task<IReadOnlyList<string?>> PermissionsAsync(Browser browser) =>
        [
            .. (await SigningInAsAPersona.UserAsync(browser)).GetProperty("permissions").EnumerateArray().Select(
                permission => permission.GetString())
        ];

    private sealed class UsersAnAdminChanges : IAppUserStore
    {
        private readonly InMemoryAppUserStore _users = new();

        public bool IsTakingARoleAwayAfterEachRead { get; set; }

        public int RolesTakenAway { get; private set; }

        public int RolesWritten { get; private set; }

        public async ValueTask<AppUser?> FindByIdAsync(AppUserId id, CancellationToken ct)
        {
            var user = await _users.FindByIdAsync(id, ct);
            if (IsTakingARoleAwayAfterEachRead && user is { Roles.Count: > 0 })
            {
                await _users.SetRolesAsync(id, [.. user.Roles.Skip(1)], ct);
                RolesTakenAway++;
            }

            return user;
        }

        public ValueTask SetRolesAsync(AppUserId user, IReadOnlyList<string> roles, CancellationToken ct)
        {
            RolesWritten++;
            return _users.SetRolesAsync(user, roles, ct);
        }

        public ValueTask<AppUser?> FindByLoginAsync(string loginProvider, string providerKey, CancellationToken ct) =>
            _users.FindByLoginAsync(loginProvider, providerKey, ct);

        public ValueTask<bool> CreateAsync(AppUser user, UserLoginInfo login, CancellationToken ct) =>
            _users.CreateAsync(user, login, ct);

        public ValueTask UpdateAsync(AppUser user, CancellationToken ct) => _users.UpdateAsync(user, ct);

        public ValueTask<bool> AddLoginAsync(AppUserId user, UserLoginInfo login, CancellationToken ct) =>
            _users.AddLoginAsync(user, login, ct);

        public ValueTask<IReadOnlyList<UserLoginInfo>> GetLoginsAsync(AppUserId user, CancellationToken ct) =>
            _users.GetLoginsAsync(user, ct);
    }
}
