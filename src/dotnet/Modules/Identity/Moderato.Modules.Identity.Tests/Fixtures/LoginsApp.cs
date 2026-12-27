using Moderato.Modules.Identity.Infrastructure.Database;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.Modules.Identity.AccountMail;

namespace Moderato.Modules.Identity.Tests;

// Everybody of the provider can sign in; the test chooses what a known address does.
internal sealed class LoginsApp(
    InvitationApp app
) : IAsyncDisposable
{
    public const string Acme = TestTenants.Acme;
    public const string AccountPage = "/my-account";
    private const string Module = "/api/moderato/identity";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public InvitationApp App => app;

    public static async Task<LoginsApp> StartAsync(
        string connectionString,
        string? knownEmail = "Refuse",
        string signIn = "Open") =>
        new(await InvitationApp.StartAsync(
            connectionString,
            configure: module => module.AddAccountPage().AddLoginLinks(links => links.AllowMerging()),
            settings: new Dictionary<string, string?>
            {
                [$"Moderato:Identity:Schemes:{BffDefaults.OpenIdConnectScheme}:SignIn"] = signIn,
                [$"Moderato:Identity:KnownEmail:{BffDefaults.OpenIdConnectScheme}"] = knownEmail,
            }));

    public static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    // Another account at the provider, as a rule with the same address.
    public static FakeOidcUser Person(string? email, bool isVerified = true, string tenant = Acme) =>
        new(Guid.NewGuid().ToString("N"), "Ada")
        {
            Email = email,
            IsEmailVerified = isVerified,
            TenantId = Guid.Parse(tenant),
        };

    public async Task<(Browser Browser, string? Page)> SignInAsync(FakeOidcUser person, string tenant = Acme)
    {
        var browser = app.App.CreateBrowser();
        using var callback = await app.App.SignInAsync(browser, person, tenant);
        return (browser, callback.Headers.Location?.ToString());
    }

    public async Task<(Browser Browser, Guid Id)> SignedInAsync(FakeOidcUser person, params string[] roles)
    {
        var (browser, page) = await SignInAsync(person);
        Assert.Equal("/", page);
        var id = await InvitationApp.IdOfAsync(browser);
        if (roles.Length == 0)
            return (browser, id);

        await GiveAsync(id, roles);
        browser.Dispose();
        return ((await SignInAsync(person)).Browser, id);
    }

    public async Task GiveAsync(Guid user, params string[] roles) =>
        await InDatabaseAsync(async db =>
        {
            db.AppUserRoles.AddRange(roles.Select(role => new AppUserRoleRow
            {
                UserId = user,
                Role = role.Split('@')[0],
                UnitId = role.EndsWith("@unit", StringComparison.Ordinal) ? RolesApp.Unit : null,
            }));
            await db.SaveChangesAsync(Cancel);
            return true;
        });

    // Goes to the provider from /bff/login/add or /prove, and comes back as the person.
    public async Task<string?> ProviderAsync(Browser browser, string path, FakeOidcUser person)
    {
        using var challenge = await browser.NavigateAsync(path);
        var answer = app.App.IdentityProvider.Authorize(challenge.Headers.Location!, person);
        return await InvitationApp.FinishAcceptingAsync(browser, answer);
    }

    public Task<string?> AddLoginAsync(Browser browser, FakeOidcUser person) =>
        ProviderAsync(browser, $"/bff/login/add?returnUrl={AccountPage}", person);

    public static Task<HttpResponseMessage> AnswerAsync(Browser browser, string step, object input) =>
        browser.SendJsonAsync(HttpMethod.Post, $"/bff/sign-in/steps/{step}", input);

    public static Task<HttpResponseMessage> CodeAsync(Browser browser, string code) =>
        AnswerAsync(browser, "link-login", new { code });

    public string CodeFor(string email) => app.ModelOf(email).GetProperty("Code").GetString()!;

    public static Task<HttpResponseMessage> RemoveOwnAsync(Browser browser, string login) =>
        browser.SendJsonAsync(HttpMethod.Delete, $"{Module}/account/logins/{login}");

    public static Task<HttpResponseMessage> RemoveAsync(Browser admin, Guid user, string login) =>
        admin.SendJsonAsync(HttpMethod.Delete, $"{Module}/users/{user}/logins/{login}");

    public static Task<HttpResponseMessage> MergeAsync(Browser admin, Guid surviving, Guid merged) =>
        admin.SendJsonAsync(HttpMethod.Post, $"{Module}/users/{surviving}/merge", new { mergedAppUserId = merged });

    // The ids of the logins on the account page, in the order in which they were added.
    public static async Task<string[]> LoginsAsync(Browser browser)
    {
        using var response = await browser.FetchAsync($"{Module}/account");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return [.. (await response.JsonAsync()).GetProperty("logins").EnumerateArray()
            .Select(login => login.GetProperty("loginId").GetString()!)];
    }

    public static async Task<bool> IsSignedInAsync(Browser browser)
    {
        using var response = await browser.FetchAsync("/me");
        return response.StatusCode == HttpStatusCode.OK;
    }

    // The messages of one type that name the user.
    public async Task<int> EventsAsync(string type, Guid user) =>
        (await app.OutboxAsync(type)).Count(body => body.Contains($"{user}", StringComparison.OrdinalIgnoreCase));

    // What the mails call the added logins.
    public string[] AddedLoginMails(string email) =>
        [.. app.MailsTo(email).Where(model => model.TryGetProperty("Login", out _))
            .Select(model => model.GetProperty("Login").GetString()!)];

    public async Task<T> InDatabaseAsync<T>(
        Func<IdentityModuleDbContext, Task<T>> work,
        string tenant = Acme)
    {
        await using var scope = app.InTenant(tenant);
        return await work(scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>());
    }

    public Task<int> LoginCountAsync(Guid user) =>
        InDatabaseAsync(db => db.UserLogins.CountAsync(login => login.UserId == user, Cancel));

    public Task<int> TurnOnSecondStepAsync(Guid user) =>
        InDatabaseAsync(db => db.Users.Where(row => row.Id == user)
            .ExecuteUpdateAsync(row => row.SetProperty(found => found.TwoFactorEnabled, true), Cancel));

    public ValueTask DisposeAsync() => app.DisposeAsync();
}
