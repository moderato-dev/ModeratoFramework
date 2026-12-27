using System.Net;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>What every built-in tenant resolver does with the cookie BFF (ADR-0064), whichever one the app
/// chooses.</summary>
public abstract class NamingTheTenant
{
    private protected const string Unknown = "0193f000-0000-7000-8000-0000000000ee";

    [Fact]
    public async Task A_request_for_a_known_tenant_runs_in_that_tenant()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        await SignInAsync(app, browser, TestTenants.Acme, "acme");

        using var response = await RequestAsync(browser, TestTenants.Acme, "acme");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var accounts = await response.Content.ReadFromJsonAsync<BffApp.AccountsResponse>(
            TestContext.Current.CancellationToken);
        Assert.Equal(TestTenants.Acme, accounts!.TenantId);
    }

    [Fact]
    public async Task An_unknown_tenant_is_not_found()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        await SignInToUnknownTenantAsync(app, browser);

        using var response = await RequestAsync(browser, Unknown, "nowhere");

        await response.AssertProblemAsync(HttpStatusCode.NotFound, TenancyProblemCodes.TenantUnknown);
    }

    [Fact]
    public async Task A_request_without_a_tenant_is_refused()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        await SignInWithoutTenantAsync(app, browser);

        using var response = await browser.FetchAsync("/accounts");

        Assert.True(
            response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
            $"{response.StatusCode}");
    }

    [Fact]
    public async Task A_user_without_a_session_in_the_tenant_does_not_get_in()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        await SignInAsync(app, browser, TestTenants.Acme, "acme");

        await AssertNoSessionAsync(browser, TestTenants.Globex, "globex");
    }

    internal abstract void Choose(TenantResolutionBuilder tenants);

    internal abstract Task<HttpResponseMessage> RequestAsync(Browser browser, string id, string slug);

    internal virtual string At(string slug) => "";

    internal virtual Task SignInToUnknownTenantAsync(BffApp app, Browser browser) =>
        SignInAsync(app, browser, TestTenants.Acme, "acme");

    internal virtual Task SignInWithoutTenantAsync(BffApp app, Browser browser) =>
        SignInAsync(app, browser, TestTenants.Acme, "acme");

    internal virtual async Task AssertNoSessionAsync(Browser browser, string id, string slug)
    {
        using var response = await RequestAsync(browser, id, slug);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private protected static FakeOidcUser Eva(string? tenant) => new("eva", "Eva")
    {
        TenantId = tenant is null ? null : Guid.Parse(tenant),
        Roles = ["auditor"],
    };

    private Task<BffApp> StartAsync() => BffApp.StartAsync(tenants: Choose);

    private async Task SignInAsync(BffApp app, Browser browser, string id, string slug)
    {
        using var callback = await app.SignInAsync(browser, Eva(id), tenant: id, at: At(slug));
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
    }
}

public sealed class NamingTheTenantByPath : NamingTheTenant
{
    internal override void Choose(TenantResolutionBuilder tenants) => tenants.UsePath("/t/{tenant}");

    internal override string At(string slug) => $"/t/{slug}";

    internal override Task<HttpResponseMessage> RequestAsync(Browser browser, string id, string slug) =>
        browser.FetchAsync($"/t/{slug}/accounts");
}

public sealed class NamingTheTenantBySubdomain : NamingTheTenant
{
    internal override void Choose(TenantResolutionBuilder tenants) => tenants.UseSubdomain("app.test");

    internal override string At(string slug) => $"https://{slug}.app.test";

    internal override Task<HttpResponseMessage> RequestAsync(Browser browser, string id, string slug) =>
        browser.FetchAsync($"https://{slug}.app.test/accounts");
}

public sealed class NamingTheTenantByHeader : NamingTheTenant
{
    internal override void Choose(TenantResolutionBuilder tenants) => tenants.UseHeader();

    internal override Task<HttpResponseMessage> RequestAsync(Browser browser, string id, string slug) =>
        browser.FetchAsync("/accounts", tenantHeader: id);
}

public sealed class NamingTheTenantBySessionChoice : NamingTheTenantInTheSession
{
    internal override void Choose(TenantResolutionBuilder tenants) => tenants.UseSessionChoice();
}

public sealed class NamingTheTenantByClaim : NamingTheTenantInTheSession
{
    internal override void Choose(TenantResolutionBuilder tenants) => tenants.UseClaim();
}

/// <summary>The request itself says nothing: signing in names the tenant.</summary>
public abstract class NamingTheTenantInTheSession : NamingTheTenant
{
    internal override Task<HttpResponseMessage> RequestAsync(Browser browser, string id, string slug) =>
        browser.FetchAsync("/accounts");

    internal override async Task SignInToUnknownTenantAsync(BffApp app, Browser browser)
    {
        using var callback = await app.SignInAsync(browser, Eva(Unknown));
    }

    internal override async Task SignInWithoutTenantAsync(BffApp app, Browser browser)
    {
        using var callback = await app.SignInAsync(browser, Eva(tenant: null));
    }

    internal override async Task AssertNoSessionAsync(Browser browser, string id, string slug)
    {
        using var login = await browser.NavigateAsync($"/bff/login?tenant={id}");
        Assert.Equal("idp.test", login.Headers.Location!.Host);
    }
}
