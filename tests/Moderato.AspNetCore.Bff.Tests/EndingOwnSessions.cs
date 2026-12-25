using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary><c>/bff/sessions</c>: a user sees where they are signed in, and ends one session, the others or
/// all.</summary>
public sealed class EndingOwnSessions
{
    private static readonly FakeOidcUser Jan = User("u-1", TestTenants.Acme);

    [Fact]
    public async Task The_list_says_which_sessions_are_open_and_which_one_is_this()
    {
        var (app, sessions, _) = await StartAsync();
        await using var _app = app;
        using var phone = await app.SignedInBrowserAsync(Jan);
        app.Time.Advance(TimeSpan.FromHours(1));
        using var laptop = await app.SignedInBrowserAsync(Jan);
        using var other = await app.SignedInBrowserAsync(User("u-2", TestTenants.Acme));
        using var signOut = await laptop.NavigateAsync(await LogoutUrlAsync(laptop));

        var list = await ListAsync(phone);

        Assert.Equal([(false, false), (true, true)], list.Select(s => (s.IsOpen, s.IsCurrent)));
        Assert.Equal(TimeSpan.FromHours(1), list[0].SignedInAt - list[1].SignedInAt);
        Assert.Equal(3, sessions.All.Count);
    }

    [Fact]
    public async Task Ending_one_session_leaves_the_others()
    {
        var (app, _, events) = await StartAsync();
        await using var _app = app;
        using var phone = await app.SignedInBrowserAsync(Jan);
        using var tablet = await app.SignedInBrowserAsync(Jan);
        using var laptop = await app.SignedInBrowserAsync(Jan);
        var ofPhone = (await ListAsync(phone)).Single(session => session.IsCurrent);

        using var ended = await laptop.FetchAsync($"/bff/sessions/{ofPhone.Id}", HttpMethod.Delete);

        Assert.Equal(HttpStatusCode.NoContent, ended.StatusCode);
        Assert.Equal(
            [HttpStatusCode.Unauthorized, HttpStatusCode.OK, HttpStatusCode.OK],
            [await StatusAsync(phone), await StatusAsync(tablet), await StatusAsync(laptop)]);
        Assert.Equal(SecurityEventKeys.SessionsEnded, events.All[^1].Key);
    }

    [Theory]
    [InlineData("?keepCurrent=true", HttpStatusCode.OK)]
    [InlineData("", HttpStatusCode.Unauthorized)]
    public async Task Signing_out_everywhere_ends_the_sessions_on_other_devices(string query, HttpStatusCode here)
    {
        var (app, _, _) = await StartAsync();
        await using var _app = app;
        using var phone = await app.SignedInBrowserAsync(Jan);
        using var laptop = await app.SignedInBrowserAsync(Jan);

        using var ended = await laptop.FetchAsync($"/bff/sessions{query}", HttpMethod.Delete);

        Assert.Equal(
            (HttpStatusCode.Unauthorized, here),
            (await StatusAsync(phone), await StatusAsync(laptop)));
    }

    [Fact]
    public async Task Nobody_ends_the_session_of_somebody_else()
    {
        var (app, sessions, _) = await StartAsync();
        await using var _app = app;
        using var jan = await app.SignedInBrowserAsync(Jan);
        using var eva = await app.SignedInBrowserAsync(User("u-2", TestTenants.Acme));

        using var response = await eva.FetchAsync($"/bff/sessions/{sessions.All[0].Session.Id}", HttpMethod.Delete);

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(jan));
    }

    [Fact]
    public async Task Ending_the_session_of_one_tenant_leaves_the_other_tenant_of_the_browser()
    {
        var (app, sessions, _) = await StartAsync();
        await using var _app = app;
        using var browser = await app.SignedInBrowserAsync(Jan);
        using var second = await app.SignInAsync(browser, User("u-1b", TestTenants.Globex), tenant: TestTenants.Globex);

        await sessions.EndAsync([sessions.All[1].Session.SessionId], TestContext.Current.CancellationToken);
        using var ended = await browser.FetchAsync("/bff/user");
        using var back = await browser.NavigateAsync($"/bff/login?tenant={TestTenants.Acme}&returnUrl=%2Faccounts");

        Assert.Equal(HttpStatusCode.Unauthorized, ended.StatusCode);
        Assert.Equal("/accounts", back.Headers.Location?.OriginalString);
        Assert.Equal([true, false], sessions.All.Select(kept => kept.Session.IsOpen));
    }

    [Fact]
    public async Task A_new_sign_in_in_the_same_browser_takes_the_place_of_the_session()
    {
        var (app, sessions, _) = await StartAsync();
        await using var _app = app;
        using var browser = await app.SignedInBrowserAsync(Jan);
        using var unlock = await app.SignInAsync(browser, Jan, BffDefaults.UnlockedPath);

        Assert.Equal([false, true], sessions.All.Select(kept => kept.Session.IsOpen));
    }

    [Fact]
    public async Task An_expired_session_is_followed_by_a_new_one()
    {
        var (app, sessions, _) = await StartAsync();
        await using var _app = app;
        using var browser = await app.SignedInBrowserAsync(Jan);
        app.Time.Advance(TimeSpan.FromDays(2));

        using var again = await app.SignInAsync(browser, Jan);

        Assert.Equal((HttpStatusCode.Redirect, 2), (again.StatusCode, sessions.All.Count));
    }

    [Fact]
    public async Task The_list_needs_a_session_and_the_header()
    {
        var (app, _, _) = await StartAsync();
        await using var _app = app;
        using var stranger = app.CreateBrowser();
        using var jan = await app.SignedInBrowserAsync(Jan);

        using var anonymous = await stranger.FetchAsync("/bff/sessions");
        using var forged = await jan.FetchAsync("/bff/sessions", HttpMethod.Delete, hasCsrfHeader: false);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(jan));
    }

    private static async Task<(BffApp App, InMemoryUserSessions Sessions, RecordedSecurityEvents Events)> StartAsync()
    {
        InMemoryUserSessions? sessions = null;
        var events = new RecordedSecurityEvents();
        var app = await BffApp.StartAsync(
            arrange: builder => builder.Services
                .AddSingleton<ISecurityEventRecorder>(events)
                .AddSingleton<IUserSessions>(
                    provider => sessions = new InMemoryUserSessions(provider.GetRequiredService<TimeProvider>())),
            tenants: tenants => tenants.UseSessionChoice(),
            session: session => session.IdleTimeout = TimeSpan.FromDays(1));
        app.Services.GetRequiredService<IUserSessions>();
        return (app, sessions!, events);
    }

    private static FakeOidcUser User(string subject, string tenant) =>
        new(subject, subject) { TenantId = Guid.Parse(tenant), Roles = ["auditor"] };

    private static async Task<HttpStatusCode> StatusAsync(Browser browser)
    {
        using var response = await browser.FetchAsync("/bff/user");
        return response.StatusCode;
    }

    private static async Task<string> LogoutUrlAsync(Browser browser)
    {
        using var response = await browser.FetchAsync("/bff/user");
        return (await response.JsonAsync()).GetProperty("logoutUrl").GetString()!;
    }

    private static async Task<IReadOnlyList<OwnSession>> ListAsync(Browser browser)
    {
        using var response = await browser.FetchAsync("/bff/sessions");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.JsonAsync()).GetProperty("sessions")
            .Deserialize<List<OwnSession>>(JsonSerializerOptions.Web)!;
    }
}
