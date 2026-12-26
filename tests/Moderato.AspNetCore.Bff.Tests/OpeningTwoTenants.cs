using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>One cookie per browser, a session per tenant behind it (ADR-0064): the tenant of the request picks
/// it. Here the tenant is a query parameter of the request, as an app's own resolver could read it.</summary>
public sealed class OpeningTwoTenants
{
    private static readonly FakeOidcUser EvaAtAcme = Eva(TestTenants.Acme);
    private static readonly FakeOidcUser EvaAtGlobex = Eva(TestTenants.Globex);

    [Fact]
    public async Task Two_tenants_in_two_tabs_both_keep_working()
    {
        await using var app = await StartAsync();
        using var browser = await SignedInToBothAsync(app);

        Assert.Equal(TestTenants.Acme, await TenantOfAccountsAsync(browser, TestTenants.Acme));
        Assert.Equal(TestTenants.Globex, await TenantOfAccountsAsync(browser, TestTenants.Globex));
        Assert.Equal(TestTenants.Acme, await TenantOfUserAsync(browser, TestTenants.Acme));
        Assert.Single(browser.Cookies, cookie => cookie.Name == "__Host-bff");
    }

    [Fact]
    public async Task Each_tenant_session_has_its_own_sign_in_event_and_session_id_in_the_audit_log()
    {
        var events = new RecordedSecurityEvents();
        await using var app = await StartAsync(events: events);
        using var browser = await SignedInToBothAsync(app);

        var acme = await SessionIdAsync(browser, TestTenants.Acme);
        var globex = await SessionIdAsync(browser, TestTenants.Globex);

        Assert.NotEqual(acme, globex);
        Assert.Equal(
            [
                (SecurityEventKeys.SignedIn, Guid.Parse(TestTenants.Acme), acme),
                (SecurityEventKeys.SignedIn, Guid.Parse(TestTenants.Globex), globex),
            ],
            events.All.Select(e => (e.Key, e.TenantId!.Value, e.SessionId!)));
    }

    [Fact]
    public async Task A_session_in_one_tenant_never_answers_a_request_for_another()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var callback = await app.SignInAsync(browser, EvaAtAcme, tenant: TestTenants.Acme);

        using var other = await browser.FetchAsync($"/accounts?in={TestTenants.Globex}");
        using var none = await browser.FetchAsync("/bff/user");

        Assert.Equal(HttpStatusCode.Unauthorized, other.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, none.StatusCode);
    }

    [Fact]
    public async Task Every_sign_in_renews_the_key_and_the_old_one_is_refused()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var first = await app.SignInAsync(browser, EvaAtAcme, tenant: TestTenants.Acme);
        var old = SessionCookie(browser);

        using var second = await app.SignInAsync(browser, EvaAtGlobex, tenant: TestTenants.Globex);
        using var thief = app.CreateBrowser();
        thief.SetCookie(old);
        using var refused = await thief.FetchAsync($"/accounts?in={TestTenants.Acme}");

        Assert.NotEqual(old.Value, SessionCookie(browser).Value);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
    }

    [Fact]
    public async Task Two_sign_ins_at_the_same_moment_both_keep_their_session()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var first = await app.SignInAsync(browser, Eva(TestTenants.Initech), tenant: TestTenants.Initech);

        // Both tabs are at the identity provider before either comes back.
        using var acmeLogin = await browser.NavigateAsync($"/bff/login?tenant={TestTenants.Acme}");
        using var globexLogin = await browser.NavigateAsync($"/bff/login?tenant={TestTenants.Globex}");
        await Task.WhenAll(
            FinishAsync(app, browser, acmeLogin, EvaAtAcme),
            FinishAsync(app, browser, globexLogin, EvaAtGlobex));

        Assert.Equal(TestTenants.Initech, await TenantOfAccountsAsync(browser, TestTenants.Initech));
        Assert.Equal(TestTenants.Acme, await TenantOfAccountsAsync(browser, TestTenants.Acme));
        Assert.Equal(TestTenants.Globex, await TenantOfAccountsAsync(browser, TestTenants.Globex));
    }

    [Fact]
    public async Task A_sign_in_begun_with_an_old_key_does_not_let_someone_else_in()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var first = await app.SignInAsync(browser, EvaAtAcme, tenant: TestTenants.Acme);
        using var thief = app.CreateBrowser();
        thief.SetCookie(SessionCookie(browser));
        using var pending = await thief.NavigateAsync($"/bff/login?tenant={TestTenants.Initech}");

        using var second = await app.SignInAsync(browser, EvaAtGlobex, tenant: TestTenants.Globex);
        await FinishAsync(app, thief, pending, new FakeOidcUser("mallory", "Mallory")
        {
            Tenant = "initech",
            TenantId = Guid.Parse(TestTenants.Initech),
        });
        using var refused = await thief.FetchAsync($"/accounts?in={TestTenants.Globex}");

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Equal(TestTenants.Globex, await TenantOfAccountsAsync(browser, TestTenants.Globex));
    }

    [Fact]
    public async Task Signing_out_ends_the_session_of_that_tenant_only()
    {
        var events = new RecordedSecurityEvents();
        await using var app = await StartAsync(events: events);
        using var browser = await SignedInToBothAsync(app);
        var session = await SessionIdAsync(browser, TestTenants.Acme);

        using var logout = await browser.NavigateAsync(await LogoutUrlAsync(browser, TestTenants.Acme));
        using var acme = await browser.FetchAsync($"/accounts?in={TestTenants.Acme}");

        Assert.Equal(HttpStatusCode.Unauthorized, acme.StatusCode);
        Assert.Equal(TestTenants.Globex, await TenantOfAccountsAsync(browser, TestTenants.Globex));
        Assert.Equal((SecurityEventKeys.SignedOut, "eva", Guid.Parse(TestTenants.Acme), session), LastOf(events));
    }

    [Fact]
    public async Task Signing_out_everywhere_ends_every_session_of_the_browser()
    {
        var events = new RecordedSecurityEvents();
        await using var app = await StartAsync(events: events);
        using var browser = await SignedInToBothAsync(app);
        var copy = SessionCookie(browser);
        var session = await SessionIdAsync(browser, TestTenants.Acme);

        using var logout = await browser.NavigateAsync(
            await LogoutUrlAsync(browser, TestTenants.Acme) + "&everywhere=true");
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
        browser.SetCookie(copy);
        using var acme = await browser.FetchAsync($"/accounts?in={TestTenants.Acme}");
        using var globex = await browser.FetchAsync($"/accounts?in={TestTenants.Globex}");

        Assert.Equal(HttpStatusCode.Unauthorized, acme.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, globex.StatusCode);
        Assert.Equal(
            (SecurityEventKeys.SignedOutEverywhere, "eva", Guid.Parse(TestTenants.Acme), session),
            LastOf(events));
        Assert.Equal(3, events.All.Count);
    }

    [Fact]
    public async Task A_slow_response_does_not_bring_back_the_old_key()
    {
        await using var app = await StartAsync(session: session => session.IdleTimeout = TimeSpan.FromDays(1));
        using var browser = app.CreateBrowser();
        using var first = await app.SignInAsync(browser, EvaAtAcme, tenant: TestTenants.Acme);
        app.Time.Advance(TimeSpan.FromHours(13));   // past half the idle timeout: the next response renews the cookie

        var slow = browser.FetchAsync($"/slow?in={TestTenants.Acme}");
        await app.Services.GetRequiredService<Gate>().Entered.Task;
        using var second = await app.SignInAsync(browser, EvaAtGlobex, tenant: TestTenants.Globex);
        Assert.Equal("/", second.Headers.Location?.ToString());
        app.Services.GetRequiredService<Gate>().Release.SetResult();
        using var response = await slow;

        Assert.Equal(TestTenants.Globex, await TenantOfAccountsAsync(browser, TestTenants.Globex));
    }

    [Fact]
    public async Task A_user_outside_the_requested_tenant_ends_on_a_page_without_a_session()
    {
        var events = new RecordedSecurityEvents();
        await using var app = await StartAsync(events: events);
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(browser, EvaAtAcme, tenant: TestTenants.Globex);
        using var page = await browser.NavigateAsync(callback.Headers.Location!.ToString());

        Assert.Equal(BffDefaults.TenantNoAccessPath, callback.Headers.Location.ToString());
        Assert.Contains(
            "You have no access to this organisation.",
            await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
        var failed = Assert.Single(events.All);
        Assert.Equal(
            (SecurityEventKeys.SignInFailed, "other-tenant", Guid.Parse(TestTenants.Globex), (string?)null),
            (failed.Key, failed.Parameters["reason"].Value, failed.TenantId!.Value, failed.AccountUserId));
    }

    [Fact]
    public async Task With_the_tenant_in_the_session_login_switches_to_a_tenant_that_is_still_signed_in()
    {
        await using var app = await BffApp.StartAsync(arrange: AddInitech);
        using var browser = await SignedInToBothAsync(app);
        Assert.Equal(TestTenants.Globex, await TenantOfUserAsync(browser, null));

        using var login = await browser.NavigateAsync($"/bff/login?tenant={TestTenants.Acme}&returnUrl=/orders");

        Assert.Equal("/orders", login.Headers.Location!.ToString());
        Assert.Equal(TestTenants.Acme, await TenantOfUserAsync(browser, null));
    }

    private static (string Key, string? UserId, Guid TenantId, string? SessionId) LastOf(
        RecordedSecurityEvents events)
    {
        var last = events.All[^1];
        Assert.Equal(last.AccountUserId, last.UserId);
        return (last.Key, last.UserId, last.TenantId!.Value, last.SessionId);
    }

    private static Task<BffApp> StartAsync(
        Action<BffSessionSettings>? session = null,
        RecordedSecurityEvents? events = null) => BffApp.StartAsync(
        session: session,
        arrange: builder =>
        {
            AddInitech(builder);
            builder.Services.AddSingleton(new Gate());
            if (events is not null)
                builder.Services.AddSingleton<ISecurityEventRecorder>(events);
        },
        tenants: tenants => tenants.UseResolver<QueryTenantResolver>());

    private static void AddInitech(Microsoft.AspNetCore.Builder.WebApplicationBuilder builder)
    {
        builder.Configuration["Moderato:MultiTenancy:Tenants:2:Id"] = TestTenants.Initech;
        builder.Configuration["Moderato:MultiTenancy:Tenants:2:Slug"] = "initech";
        builder.Configuration["Moderato:MultiTenancy:Tenants:2:Name"] = "Initech";
    }

    private static FakeOidcUser Eva(string tenant) => new("eva", "Eva")
    {
        TenantId = Guid.Parse(tenant),
        Roles = ["auditor"],
    };

    private static async Task<Browser> SignedInToBothAsync(BffApp app)
    {
        var browser = app.CreateBrowser();
        using var first = await app.SignInAsync(browser, EvaAtAcme, tenant: TestTenants.Acme);
        using var second = await app.SignInAsync(browser, EvaAtGlobex, tenant: TestTenants.Globex);
        return browser;
    }

    private static async Task FinishAsync(BffApp app, Browser browser, HttpResponseMessage login, FakeOidcUser user)
    {
        var authorization = app.IdentityProvider.Authorize(login.Headers.Location!, user);
        using var callback = await browser.PostFormAsync(
            authorization.RedirectUri,
            authorization.Fields,
            isCrossSite: true);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
    }

    private static BrowserCookie SessionCookie(Browser browser) =>
        Assert.Single(browser.Cookies, cookie => cookie.Name == "__Host-bff");

    private static async Task<string?> TenantOfAccountsAsync(Browser browser, string tenant)
    {
        using var response = await browser.FetchAsync($"/accounts?in={tenant}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var accounts = await response.Content.ReadFromJsonAsync<BffApp.AccountsResponse>(
            TestContext.Current.CancellationToken);
        return accounts!.TenantId;
    }

    private static async Task<string> SessionIdAsync(Browser browser, string tenant)
    {
        using var response = await browser.FetchAsync($"/origin?in={tenant}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<string>(TestContext.Current.CancellationToken))!;
    }

    private static async Task<string?> TenantOfUserAsync(Browser browser, string? tenant) =>
        (await UserAsync(browser, tenant)).GetProperty("tenantId").GetString();

    private static async Task<string> LogoutUrlAsync(Browser browser, string tenant) =>
        (await UserAsync(browser, tenant)).GetProperty("logoutUrl").GetString()! + $"&in={tenant}";

    private static async Task<JsonElement> UserAsync(Browser browser, string? tenant)
    {
        using var response = await browser.FetchAsync("/bff/user" + (tenant is null ? "" : $"?in={tenant}"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

#pragma warning disable CA1812 // Created by dependency injection.
    private sealed class QueryTenantResolver : ITenantResolver
#pragma warning restore CA1812
    {
        public ValueTask<TenantReference?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
            ValueTask.FromResult(
                context.Request.Query["in"].FirstOrDefault() is { } id ? TenantReference.ById(id) : null);
    }

    internal sealed class Gate
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
